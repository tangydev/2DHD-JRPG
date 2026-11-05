using UnityEngine;
using UnityEngine.InputSystem;

// Anything the player can click to walk up to and use, RuneScape style: someone to talk to, a chest, a door...
// Clicking it makes the player walk next to it (following it if it moves), then calls Interact().
//
// To make a new kind of interaction: subclass this and fill in Interact(). See TalkTo.cs for an example.
// It needs a collider for the mouse to hit. If it has none, a character-sized trigger capsule is added for you.
// (Triggers don't block tiles, so the player can still walk through it. See PlayerController.IsBlocked.)
public abstract class Interactable : MonoBehaviour
{
    // What happens when the player reaches us.
    public abstract void Interact(PlayerController player);

    // The tile we're standing on.
    public Vector2Int Tile => PlayerController.WorldToTile(transform.position);

    protected virtual void Awake()
    {
        if (GetComponentInChildren<Collider>()) return;
        var clickArea = gameObject.AddComponent<CapsuleCollider>();
        clickArea.isTrigger = true;
        clickArea.radius = 0.4f;
        clickArea.height = 2.2f;
        clickArea.center = new Vector3(0f, 1.1f, 0f);
    }

    // The interactable under the mouse, or null. If several line up, the one nearest the camera wins.
    public static Interactable UnderMouse()
    {
        if (Mouse.current == null || !Camera.main) return null;
        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

        Interactable closest = null;
        float closestDistance = float.MaxValue;
        // Collide (not Ignore) so the ray hits trigger colliders too.
        foreach (RaycastHit hit in Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Collide))
        {
            var thing = hit.collider.GetComponentInParent<Interactable>();
            if (thing && hit.distance < closestDistance)
            {
                closest = thing;
                closestDistance = hit.distance;
            }
        }
        return closest;
    }
}
