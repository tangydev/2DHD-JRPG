using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// RuneScape-style movement: left-click a tile and the player walks there, one tile per game tick.
//  - The world is a grid of 1x1 tiles. Tile (x, z) covers x..x+1, z..z+1, and its center is (x+0.5, z+0.5).
//    Tiles can be raised (see TileTerrain): you walk up ramps, but can't step up or off a cliff.
//  - The game "ticks" every 0.3 seconds. On each tick the player steps one tile along its path.
//    Between ticks we just slide smoothly from the old tile to the new one, so it looks fluid.
//  - A tile is blocked if a collider (tree trunk, rock...) sits on it. Paths are found with
//    breadth-first search, which spreads out from the player one step at a time until it hits the goal.
//  - Clicking something Interactable (like an NPC) walks us next to it, following it if it moves,
//    and then interacts with it (see Interactable).
public class PlayerController : MonoBehaviour
{
    [Tooltip("Seconds per game tick. The player moves one tile per tick.")]
    public float tickLength = 0.3f;
    [Tooltip("Any character sprite (SpriteSheetCharacter, CharacterSprite...). It's told how we move so it can animate.")]
    public PixelSprite sprite;
    [Tooltip("Give up searching after this many tiles, so a click on an unreachable spot can't freeze the game.")]
    public int maxSearchTiles = 3000;
    [Tooltip("The true tile outline fades out after standing still for this many seconds.")]
    public float trueTileFadeDelay = 3f;

    // Tile offsets we can step to. Diagonals count as one step, like in RuneScape.
    static readonly Vector2Int[] Steps =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    // Raised once per game tick, after we've (maybe) stepped. Party followers listen for it.
    public event System.Action Ticked;
    // Raised when a click sends us somewhere new. Anything that should stop when we walk off (like dialogue) listens for it.
    public event System.Action StartedWalking;
    public Vector2Int Tile => WorldToTile(to);           // the tile the game counts us as standing on
    public Vector2Int PreviousTile => WorldToTile(from); // where we were the tick before
    public float TickProgress => tickTimer / tickLength;  // how far through the current step, 0 to 1

    static readonly Collider[] hits = new Collider[1];
    readonly Queue<Vector2Int> path = new();
    Vector3 from, to;      // the step we're sliding through right now
    float tickTimer;
    TileMarker destination; // a four-corner box on the tile we're headed to
    TileMarker trueTile;    // an outline on the tile the game counts us as standing on
    float stillTime;        // seconds since we last moved
    Interactable target;    // what we're walking up to, to interact with when we get there

    void Awake()
    {
        // The old free-movement controller needed a CharacterController. Tiles replace it, and it would block our own tile.
        var oldController = GetComponent<CharacterController>();
        if (oldController) oldController.enabled = false;

        // The grid + hover highlight. Added here if the scene doesn't already have one.
        if (!FindFirstObjectByType<TileGrid>()) gameObject.AddComponent<TileGrid>();

        destination = TileMarker.Create("Destination Marker", TileMarker.Style.Corners, new Color(0.85f, 0.68f, 0.4f, 0.5f));
        trueTile = TileMarker.Create("True Tile", TileMarker.Style.Outline, new Color(0.65f, 0.8f, 0.85f, 0.4f));
    }

    void Start()
    {
        // Start standing in the middle of the tile we were placed on. This is in Start, not Awake,
        // so any terrain has read its map and knows how high that tile is.
        from = to = TileCenter(WorldToTile(transform.position));
        transform.position = to;
    }

    void Update()
    {
        if (PauseMenu.IsPaused) return;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            ClickToMove();

        // The tick clock. A while loop (not if) so a slow frame can never skip a tick.
        tickTimer += Time.deltaTime;
        while (tickTimer >= tickLength)
        {
            tickTimer -= tickLength;
            Tick();
        }

        // Slide from the previous tile toward the current one over the length of the tick.
        transform.position = Vector3.Lerp(from, to, tickTimer / tickLength);

        if (sprite)
        {
            // Pretend-velocity: it only tells the sprite which way we face and whether to play the walk animation.
            Vector3 step = to - from;
            sprite.SetVelocity(step / tickLength);
        }

        // The true tile: always where the game counts us, fading out once we've stood still a while.
        bool moving = path.Count > 0 || from != to;
        stillTime = moving ? 0f : stillTime + Time.deltaTime;
        trueTile.Show(WorldToTile(to));
        trueTile.SetAlpha(1f - Mathf.Clamp01((stillTime - trueTileFadeDelay) / 0.5f)); // half a second to fade
    }

    // One game tick: move onto the next tile of the path, if there is one.
    void Tick()
    {
        from = to;
        if (target && !TryInteract())
        {
            WalkTo(target.Tile); // plan again every tick, because it may have moved
            if (path.Count == 0) target = null; // we can't get any closer, so give up ("I can't reach that!")
        }
        if (path.Count > 0) to = TileCenter(path.Dequeue());
        TryInteract(); // this step may have brought us next to it
        if (path.Count == 0 && from == to) destination.Hide();
        Ticked?.Invoke();
    }

    void ClickToMove()
    {
        if (DayNightCycle.MouseOverButtons()) return; // that click was for a developer button, not the ground
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return; // a click on the UI, like a dialogue choice

        // Clicked something we can interact with? Head for it. Otherwise head for the tile under the mouse.
        Interactable clicked = Interactable.UnderMouse();
        Vector2Int goal;
        if (clicked) goal = clicked.Tile;
        else if (!TileGrid.MouseTile(out goal)) return;

        target = clicked;
        WalkTo(goal);
        StartedWalking?.Invoke();
    }

    void WalkTo(Vector2Int goal)
    {
        // Plan from the tile we're walking toward, so the path continues smoothly instead of jerking back.
        List<Vector2Int> newPath = FindPath(WorldToTile(to), goal);
        path.Clear();
        foreach (var tile in newPath) path.Enqueue(tile);
        if (newPath.Count > 0) destination.Show(newPath[^1]);
    }

    // If we're close enough to our target, stop and interact with it.
    bool TryInteract()
    {
        if (!target || !InReach(WorldToTile(to), target.Tile)) return false;
        path.Clear();
        destination.Hide();
        Interactable reached = target;
        target = null;
        reached.Interact(this);
        return true;
    }

    // Close enough to interact: on a tile touching it (sides or corners) with no cliff in between.
    static bool InReach(Vector2Int us, Vector2Int them)
    {
        Vector2Int d = them - us;
        if (Mathf.Abs(d.x) > 1 || Mathf.Abs(d.y) > 1) return false;
        if (d.x == 0 || d.y == 0) return us == them || TileTerrain.CanStep(us, them);
        Vector2Int corner = us + new Vector2Int(d.x, 0); // diagonal: the ground has to connect around a corner
        return TileTerrain.CanStep(us, corner) && TileTerrain.CanStep(corner, them);
    }

    // Breadth-first search. Returns the tiles to walk through (not including the start),
    // ending at the goal, or at the reachable tile closest to it if the goal is blocked (like clicking a tree).
    List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal)
    {
        var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var frontier = new Queue<Vector2Int>();
        frontier.Enqueue(start);
        Vector2Int best = start;

        while (frontier.Count > 0 && cameFrom.Count < maxSearchTiles)
        {
            Vector2Int current = frontier.Dequeue();
            if (Distance(current, goal) < Distance(best, goal)) best = current;
            if (current == goal) break;

            foreach (Vector2Int step in Steps)
            {
                Vector2Int next = current + step;
                if (cameFrom.ContainsKey(next) || !CanMove(current, step)) continue;
                cameFrom[next] = current;
                frontier.Enqueue(next);
            }
        }

        // Walk backwards from the best tile to the start, then flip the list around.
        var result = new List<Vector2Int>();
        for (Vector2Int tile = best; tile != start; tile = cameFrom[tile]) result.Add(tile);
        result.Reverse();
        return result;
    }

    // Can we take this step? The tile must be free, and the ground has to connect: no stepping up or
    // off a cliff (see TileTerrain.CanStep). A diagonal step must also work by going around either
    // corner, so you can't cut past a tree or the edge of a cliff.
    // Public and static so NPCs (see NpcWander) walk by exactly the same rules as the player.
    public static bool CanMove(Vector2Int current, Vector2Int step)
    {
        Vector2Int next = current + step;
        if (IsBlocked(next)) return false;
        if (step.x == 0 || step.y == 0) return TileTerrain.CanStep(current, next);

        Vector2Int sideA = current + new Vector2Int(step.x, 0), sideB = current + new Vector2Int(0, step.y);
        return !IsBlocked(sideA) && !IsBlocked(sideB)
            && TileTerrain.CanStep(current, sideA) && TileTerrain.CanStep(sideA, next)
            && TileTerrain.CanStep(current, sideB) && TileTerrain.CanStep(sideB, next);
    }

    static float Distance(Vector2Int a, Vector2Int b) => (a - b).sqrMagnitude;

    // A tile is blocked if any solid collider overlaps a box sitting on it.
    // The box starts a little above the ground so the ground itself doesn't count.
    public static bool IsBlocked(Vector2Int tile)
    {
        Vector3 center = TileCenter(tile) + Vector3.up * 0.75f;
        return Physics.OverlapBoxNonAlloc(center, new Vector3(0.45f, 0.5f, 0.45f), hits,
                   Quaternion.identity, ~0, QueryTriggerInteraction.Ignore) > 0;
    }

    public static Vector2Int WorldToTile(Vector3 p) => new(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
    public static Vector3 TileCenter(Vector2Int t) => new(t.x + 0.5f, TileTerrain.Height(t), t.y + 0.5f);
}
