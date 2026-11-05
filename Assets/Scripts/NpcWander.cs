using UnityEngine;

// Makes a character wander around its home tile, like townsfolk in RuneScape or Dragon Quest.
// Every game tick that it's standing still, there's a small chance it picks a random tile near home
// and walks there, one tile per tick, by the same rules as the player (no walking through trees or off cliffs).
//
// To make a new NPC: a GameObject with any character sprite (like SpriteSheetCharacter) plus this component.
// Or use the menu GameObject > 2D-HD > NPC, which sets it all up for you (see Assets/Editor/NpcCreator.cs).
//
// It walks "the dumb way", like RuneScape NPCs: each step heads straight for the goal, and if something
// is in the way it gives up and rests where it is. That keeps it inside its area with no pathfinding needed.
// It has no collider, so the player can walk right through it (like the party follower).
[DefaultExecutionOrder(10)] // after PlayerController, so we slide in step with its tick
public class NpcWander : MonoBehaviour
{
    [Tooltip("This NPC's sprite. Found automatically if it's on the same GameObject.")]
    public PixelSprite sprite;
    [Tooltip("How many tiles from home it may go. 3 = a 7x7 area with home in the middle.")]
    public int wanderRadius = 3;
    [Tooltip("Each tick it's standing still, the chance it sets off somewhere new. 0.1 = about every 3 seconds.")]
    [Range(0f, 1f)] public float walkChance = 0.1f;

    // Set while something needs it to hold still, like a conversation (see TalkTo). It finishes its step, then waits.
    public bool Paused { get; set; }

    PlayerController clock;      // the player keeps the game's tick, so everyone steps in time together
    Vector2Int home, tile, goal; // where it lives, where it stands, where it's headed
    Vector3 from, to;            // the step we're sliding through right now

    void Start()
    {
        if (!sprite) sprite = GetComponent<PixelSprite>();
        home = tile = goal = PlayerController.WorldToTile(transform.position);
        from = to = PlayerController.TileCenter(tile);
        transform.position = to;

        clock = FindFirstObjectByType<PlayerController>();
        if (clock) clock.Ticked += OnTick;
    }

    void OnDestroy()
    {
        if (clock) clock.Ticked -= OnTick;
    }

    // One game tick: maybe pick somewhere new to go, then take one step toward it.
    void OnTick()
    {
        from = to;
        if (Paused)
        {
            goal = tile; // forget where it was going, so it doesn't set off the moment the chat ends
            return;
        }
        if (tile == goal && Random.value < walkChance)
            goal = home + new Vector2Int(Random.Range(-wanderRadius, wanderRadius + 1),
                                         Random.Range(-wanderRadius, wanderRadius + 1));
        if (tile == goal) return;

        Vector2Int next = StepTowardGoal();
        if (next == tile) goal = tile; // blocked: give up and rest here
        tile = next;
        to = PlayerController.TileCenter(tile);
    }

    // Straight toward the goal: diagonally if it can, otherwise along just x or just z.
    // Returns the tile we're on if every way is blocked.
    Vector2Int StepTowardGoal()
    {
        // System.Math.Sign gives -1, 0 or 1. (Unity's Mathf.Sign gives 1 for zero, which we don't want.)
        var step = new Vector2Int(System.Math.Sign(goal.x - tile.x), System.Math.Sign(goal.y - tile.y));
        Vector2Int[] tries = { step, new(step.x, 0), new(0, step.y) };
        foreach (Vector2Int t in tries)
            if (t != Vector2Int.zero && PlayerController.CanMove(tile, t)) return tile + t;
        return tile;
    }

    void Update()
    {
        if (!clock) return;
        // Slide from tile to tile over the tick, exactly the way the player does.
        transform.position = Vector3.Lerp(from, to, clock.TickProgress);
        // The sprite works out which way to face from this, relative to the camera, just like the hero.
        if (sprite) sprite.SetVelocity((to - from) / clock.tickLength);
    }

    // Shows the wander area as a yellow box in the Scene view while this NPC is selected.
    void OnDrawGizmosSelected()
    {
        Vector2Int center = Application.isPlaying ? home : PlayerController.WorldToTile(transform.position);
        float size = wanderRadius * 2 + 1;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3(center.x + 0.5f, transform.position.y, center.y + 0.5f), new Vector3(size, 0f, size));
    }
}
