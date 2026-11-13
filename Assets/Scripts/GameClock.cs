using UnityEngine;
using UnityEngine.SceneManagement;

// The game's clock. Like RuneScape, the world moves in "ticks": every 0.3 seconds everything that
// moves (the player, NPCs...) takes one step at the same moment. Between ticks they slide smoothly, using
// TickProgress to know how far through the step they are.
//
// To react to ticks:   GameClock.Ticked += MyTickMethod;   (and -= it in OnDestroy)
// To slide smoothly:   transform.position = Vector3.Lerp(from, to, GameClock.TickProgress);
//
// It adds itself to every scene when you press Play, so there's nothing to set up. If you want to tweak
// the tick length in the Inspector, add a GameClock to the scene yourself and it'll use that one instead.
[DefaultExecutionOrder(-100)] // before everything else, so all movers see the new tick in the same frame
public class GameClock : MonoBehaviour
{
    [Tooltip("Seconds per game tick. Everything that walks moves one tile per tick.")]
    public float tickLength = 0.3f;

    // Raised once per game tick. Anything that steps in time with the world listens for it.
    public static event System.Action Ticked;

    // The static "shortcuts" everyone else uses, so nobody needs to find the GameClock first.
    public static float TickLength => instance ? instance.tickLength : 0.3f;
    public static float TickProgress => instance ? instance.tickTimer / instance.tickLength : 0f; // 0 to 1

    static GameClock instance;
    float tickTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AddToEveryScene()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (!FindFirstObjectByType<GameClock>()) new GameObject("Game Clock").AddComponent<GameClock>();
        };
    }

    void Awake()
    {
        instance = this;
    }

    void Update()
    {
        if (PauseMenu.IsPaused) return; // the clock stops, so the whole world freezes

        // A while loop (not if) so a slow frame can never skip a tick.
        tickTimer += Time.deltaTime;
        while (tickTimer >= tickLength)
        {
            tickTimer -= tickLength;
            Ticked?.Invoke();
        }
    }
}
