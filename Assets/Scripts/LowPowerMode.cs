using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Keeps a laptop cool while playtesting. Press L in Play mode to switch it on or off (your choice is remembered).
//  - Low power: 30 fps, a quarter of the pixels, and no tilt-shift blur, anti-aliasing or soft shadows.
//  - Full quality: everything back on, capped at 60 fps. Use this to judge how the game really looks.
//
// It adds itself to every scene when you press Play, so there's nothing to set up. It only runs in the
// Editor and in development builds; a finished game should get a proper graphics settings menu instead.
public class LowPowerMode : MonoBehaviour
{
    const int LowPowerFps = 30;
    const int FullFps = 60;
    const float LowPowerRenderScale = 0.5f; // half the width and half the height, so a quarter of the pixels
    const string SaveKey = "LowPowerMode";

    // CameraController checks this and leaves vSync alone, because vSync would override our frame cap.
    public static bool ControlsFrameRate { get; private set; }

    bool on;
    UniversalRenderPipelineAsset pipeline;
    UniversalAdditionalCameraData cameraData;
    Light moon;
    DepthOfField depthOfField;
    Bloom bloom;

    // The scene's real settings, put back when low power is off.
    float fullRenderScale;
    AntialiasingMode fullAntialiasing;
    LightShadows fullShadows;
    bool fullBloomFiltering;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AddToEveryScene()
    {
        ControlsFrameRate = true;
        SceneManager.sceneLoaded += (scene, mode) => new GameObject("Low Power Mode").AddComponent<LowPowerMode>();
    }
#endif

    void Awake()
    {
        // The render scale lives on a shared asset, so remember it now and restore it in OnDestroy.
        pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        fullRenderScale = pipeline.renderScale;
    }

    void Start()
    {
        if (Camera.main)
        {
            cameraData = Camera.main.GetUniversalAdditionalCameraData();
            fullAntialiasing = cameraData.antialiasing;
        }

        moon = RenderSettings.sun;
        if (moon) fullShadows = moon.shadows;

        var volume = FindFirstObjectByType<Volume>();
        if (volume)
        {
            // volume.profile returns a runtime copy, so changing it won't modify the asset on disk.
            volume.profile.TryGet(out depthOfField);
            volume.profile.TryGet(out bloom);
            if (bloom) fullBloomFiltering = bloom.highQualityFiltering.value;
        }

        on = PlayerPrefs.GetInt(SaveKey, 1) == 1; // on by default
        Apply();
    }

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.lKey.wasPressedThisFrame) return;
        on = !on;
        PlayerPrefs.SetInt(SaveKey, on ? 1 : 0);
        Apply();
    }

    void Apply()
    {
        // vSync has to be off, or Unity ignores targetFrameRate.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = on ? LowPowerFps : FullFps;

        pipeline.renderScale = on ? LowPowerRenderScale : fullRenderScale;
        if (cameraData) cameraData.antialiasing = on ? AntialiasingMode.None : fullAntialiasing;
        if (moon) moon.shadows = on ? LightShadows.Hard : fullShadows;
        if (depthOfField) depthOfField.active = !on;
        if (bloom) bloom.highQualityFiltering.value = !on && fullBloomFiltering;

        Debug.Log($"Low power mode {(on ? "ON" : "OFF")}. Press L in the Game view to switch.");
    }

    GUIStyle badge;

    // A small badge at the top of the screen while low power is on, so you know why it looks softer.
    void OnGUI()
    {
        if (!on) return;
        int fontSize = Mathf.Max(12, Screen.height / 50); // scales with the window, so it's readable on any screen
        badge ??= new GUIStyle(GUI.skin.box) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        badge.fontSize = fontSize;
        badge.normal.textColor = new Color(1f, 0.8f, 0.35f);

        var text = new GUIContent("LOW POWER MODE   (press L for full quality)");
        Vector2 size = badge.CalcSize(text) + new Vector2(fontSize * 1.5f, fontSize * 0.6f);
        GUI.Box(new Rect((Screen.width - size.x) / 2f, fontSize * 0.5f, size.x, size.y), text, badge);
    }

    void OnDestroy() => pipeline.renderScale = fullRenderScale;
}
