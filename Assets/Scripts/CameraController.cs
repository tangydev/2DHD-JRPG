using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Smooth follow + zoom camera for a 2D-HD scene.
//  - Follows the target with Vector3.SmoothDamp, a critically damped spring: it eases in and out
//    and never overshoots or wobbles, independent of frame rate.
//  - The scroll wheel moves a *target* zoom; the actual zoom glides toward it the same way.
//  - Zoom is interpolated in log space, so each scroll notch feels equally big near or far.
//  - Zooming in also lowers the camera angle for a more cinematic view (like Octopath Traveler).
//  - Moves the Depth of Field blur so it starts just *behind* the target: faraway things go soft,
//    while the player (and everything between them and the camera) stays sharp.
//  - Holds the settings for trees and other sprites turning see-through near the player (see PixelSprite).
// Runs before other scripts' LateUpdate so sprites face this frame's final camera rotation.
[DefaultExecutionOrder(-100)]
public class CameraController : MonoBehaviour
{
    [Header("Follow")]
    public Transform target;
    [Tooltip("Point on the target to look at, relative to its feet.")]
    public Vector3 targetOffset = new(0f, 1f, 0f);
    [Tooltip("Roughly how many seconds the camera takes to catch up. Lower = tighter.")]
    public float followSmoothTime = 0.25f;

    [Header("Zoom (scroll wheel)")]
    public float minDistance = 6f;
    public float maxDistance = 30f;
    [Range(0f, 1f), Tooltip("0 = fully zoomed in, 1 = fully zoomed out.")]
    public float startZoom = 0.35f;
    [Tooltip("How much one scroll notch zooms, as a fraction of the full range.")]
    public float zoomStep = 0.08f;
    public float zoomSmoothTime = 0.2f;

    [Header("Angle")]
    [Tooltip("Pitch (degrees down) when fully zoomed in.")]
    public float closePitch = 22f;
    [Tooltip("Pitch (degrees down) when fully zoomed out.")]
    public float farPitch = 45f;
    [Tooltip("Compass angle the camera looks from. Changes while you rotate; this is also the starting value.")]
    public float yaw = 0f;

    [Header("Rotate and tilt (right- or middle-drag, or A/D to rotate, W/S to tilt)")]
    [Tooltip("Degrees of rotation per pixel of mouse drag.")]
    public float dragSpeed = 0.3f;
    [Tooltip("Degrees per second when rotating with the keyboard.")]
    public float keySpeed = 120f;
    public float yawSmoothTime = 0.08f;
    [Tooltip("The camera can tilt this far above/below the angle the zoom level picks (degrees).")]
    public float minPitch = 8f;
    public float maxPitch = 80f;

    [Header("Distance blur (Depth Of Field on the Volume, Gaussian mode)")]
    [Tooltip("Global Volume with a Depth Of Field override. Its blur is moved to start behind the target.")]
    public Volume volume;
    [Tooltip("Things start to blur this far behind the player (world units). Keep it above ~2 so the player is never blurred.")]
    public float blurStart = 4f;
    [Tooltip("...and are fully blurred this much farther back.")]
    public float blurRange = 25f;

    [Header("See-through near the player")]
    [Tooltip("Trees, torches and other objects closer to the player than this (in tiles) fade out.")]
    public float fadeRadius = 2.5f;
    [Range(0f, 1f), Tooltip("How solid a faded object stays. 0 = invisible, 1 = no fading.")]
    public float fadedOpacity = 0.35f;
    [Tooltip("Seconds to fade fully in or out.")]
    public float fadeTime = 0.25f;
    [Tooltip("Only fade objects on the camera's side of the player (the ones that could hide them).")]
    public bool fadeOnlyInFront = false;

    [Header("Extras")]
    [Tooltip("Sync frames to the monitor. Without it, motion can look uneven no matter how smooth the math is.")]
    public bool vSync = true;

    Vector3 focusPoint, focusVelocity;
    float zoom, zoomTarget, zoomVelocity;
    float yawTarget, yawVelocity;
    float pitchOffset, pitchOffsetTarget, pitchOffsetVelocity; // added on top of the zoom-based pitch
    DepthOfField depthOfField;

    // The active camera controller, so sprites can read the fade settings and find the player.
    public static CameraController Current { get; private set; }
    void OnEnable() => Current = this;
    void OnDisable() { if (Current == this) Current = null; }

    void Start()
    {
        if (vSync && !LowPowerMode.ControlsFrameRate) QualitySettings.vSyncCount = 1;
        // volume.profile returns a runtime copy, so changing it won't modify the asset on disk.
        if (volume) volume.profile.TryGet(out depthOfField);
        SnapToTarget();
    }

    void LateUpdate()
    {
        if (!PauseMenu.IsPaused && Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y; // about +-1 per wheel notch
            zoomTarget = Mathf.Clamp01(zoomTarget - scroll * zoomStep);

            // Hold the right or middle mouse button (OSRS style) and drag to spin around the player.
            if (Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed)
            {
                Vector2 drag = Mouse.current.delta.ReadValue();
                yawTarget += drag.x * dragSpeed;
                pitchOffsetTarget -= drag.y * dragSpeed; // drag down = look more from above
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                float key = (keyboard.eKey.isPressed || keyboard.dKey.isPressed ? 1f : 0f)
                          - (keyboard.qKey.isPressed || keyboard.aKey.isPressed ? 1f : 0f);
                yawTarget -= key * keySpeed * Time.deltaTime;
                float tilt = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                pitchOffsetTarget += tilt * keySpeed * Time.deltaTime;
            }
        }

        // SmoothDampAngle is SmoothDamp that understands 359 degrees is next to 0.
        yaw = Mathf.SmoothDampAngle(yaw, yawTarget, ref yawVelocity, yawSmoothTime);
        // Keep the *final* pitch inside its limits by clamping the offset to what's left over.
        float basePitch = Mathf.Lerp(closePitch, farPitch, zoomTarget);
        pitchOffsetTarget = Mathf.Clamp(pitchOffsetTarget, minPitch - basePitch, maxPitch - basePitch);
        pitchOffset = Mathf.SmoothDamp(pitchOffset, pitchOffsetTarget, ref pitchOffsetVelocity, yawSmoothTime);

        zoom = Mathf.SmoothDamp(zoom, zoomTarget, ref zoomVelocity, zoomSmoothTime);
        if (target)
            focusPoint = Vector3.SmoothDamp(focusPoint, target.position + targetOffset, ref focusVelocity, followSmoothTime);

        ApplyTransform();
    }

    // Jump straight to the target with no smoothing.
    public void SnapToTarget()
    {
        zoom = zoomTarget = startZoom;
        zoomVelocity = 0f;
        yawTarget = yaw;
        pitchOffset = pitchOffsetTarget = pitchOffsetVelocity = 0f;
        yawVelocity = 0f;
        focusVelocity = Vector3.zero;
        if (target) focusPoint = target.position + targetOffset;
        ApplyTransform();
    }

    void ApplyTransform()
    {
        float distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(minDistance), Mathf.Log(maxDistance), zoom));
        Quaternion rotation = Quaternion.Euler(Mathf.Clamp(Mathf.Lerp(closePitch, farPitch, zoom) + pitchOffset, minPitch, maxPitch), yaw, 0f);

        // Orbit: start at the focus point and back away along the view direction.
        transform.SetPositionAndRotation(focusPoint - rotation * Vector3.forward * distance, rotation);

        // 'distance' is how far the player is from the camera. Gaussian blur only blurs things farther than
        // gaussianStart, so starting it behind the player keeps them (and anything in front) sharp.
        if (depthOfField)
        {
            depthOfField.gaussianStart.value = distance + blurStart;
            depthOfField.gaussianEnd.value = distance + blurStart + blurRange;
            depthOfField.focusDistance.value = distance; // used only if you switch the Volume to Bokeh mode
        }
    }

    // Preview the framing in the Scene view while you tweak values in Edit mode.
    void OnValidate()
    {
        if (!Application.isPlaying) SnapToTarget();
    }
}
