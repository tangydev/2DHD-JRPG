using System.Collections.Generic;
using UnityEngine;

// A party member who walks one step behind the leader, always stepping onto the tile the leader just
// left, like the party trailing the hero in Dragon Quest or EarthBound. For a longer line, give each
// follower the next Place In Line: 1 walks right behind the leader, 2 behind that, and so on.
// Followers have no collider, so they never get in the way (the leader can walk right through them).
[DefaultExecutionOrder(10)] // after PlayerController, so we slide in step with its tick
public class PartyFollower : MonoBehaviour
{
    public PlayerController leader;
    [Tooltip("1 = right behind the leader, 2 = one further back, and so on.")]
    public int placeInLine = 1;
    [Tooltip("This follower's sprite. It's told how we move so it can animate.")]
    public PixelSprite sprite;

    readonly List<Vector2Int> trail = new(); // tiles the leader has left, newest first
    Vector3 from, to;                        // the step we're sliding through right now

    void Start()
    {
        from = to = PlayerController.TileCenter(PlayerController.WorldToTile(transform.position));
        transform.position = to;
        if (leader) leader.Ticked += OnLeaderTick;
    }

    void OnDestroy()
    {
        if (leader) leader.Ticked -= OnLeaderTick;
    }

    // Every game tick: if the leader stepped, remember the tile it left and head for our spot in the trail.
    void OnLeaderTick()
    {
        from = to;
        if (leader.PreviousTile == leader.Tile) return; // the leader stood still, so we do too

        trail.Insert(0, leader.PreviousTile);
        if (trail.Count > placeInLine) trail.RemoveAt(trail.Count - 1);
        if (trail.Count == placeInLine) to = PlayerController.TileCenter(trail[placeInLine - 1]);
    }

    void Update()
    {
        if (!leader) return;
        // Slide from tile to tile over the leader's tick, exactly the way the leader does.
        transform.position = Vector3.Lerp(from, to, leader.TickProgress);
        if (sprite) sprite.SetVelocity((to - from) / leader.tickLength);
    }
}
