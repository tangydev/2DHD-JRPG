using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Turns the clock. It moves the sun and moon across the sky (PixelSky draws them), and fades the light,
// ambient color, fog and sky between night, sunrise, day and sunset. Torches light up at dusk, and
// NightOnly things (fireflies, glows) come out at night.
//  - Drag Hour in the Inspector to preview any time of day in the Scene view.
//  - Developer buttons (top right, in Play mode): -1 h, +1 h and Pause. The [ and ] keys also step an hour.
[ExecuteAlways]
public class DayNightCycle : MonoBehaviour
{
    [Range(0f, 24f)] public float hour = 21f;
    [Tooltip("Real minutes for a whole day to pass. 12 = one game hour every 30 seconds.")]
    public float minutesPerDay = 12f;
    public bool paused;

    [Tooltip("The scene's directional light. It's the sun while the sun is up, and the moon at night.")]
    public Light skyLight;
    [Tooltip("The sky. The fog takes its horizon colors, so faraway things fade into the sky.")]
    public PixelSky sky;

    [Header("Light")]
    public Color sunLight = new(1f, 0.96f, 0.88f);
    public Color sunsetLight = new(1f, 0.55f, 0.3f);
    public float sunIntensity = 0.9f;
    public Color moonLight = new(0.6f, 0.7f, 1f);
    public float moonIntensity = 0.6f;

    [Header("Ambient (the light in the shadows)")]
    public Color dayAmbient = new(0.42f, 0.47f, 0.58f);
    public Color twilightAmbient = new(0.35f, 0.28f, 0.38f);
    public Color nightAmbient = new(0.12f, 0.15f, 0.28f);

    [Header("Clouds")]
    [Range(0f, 1f)] public float cloudCover = 0.45f;
    [Range(0f, 1f), Tooltip("How much a passing cloud dims the sunlight on the ground.")]
    public float cloudShadow = 0.35f;
    [Tooltip("How fast the clouds and their shadows drift, in tiles per second.")]
    public float windSpeed = 0.6f;

    // 0 in full daylight, 1 at night. Torches and NightOnly things read this. Without a cycle, it's always night.
    public static float Darkness { get; private set; } = 1f;

    static Rect buttons; // where the developer buttons are on screen, so clicking them doesn't walk you there

    Vector2 wind;        // how far the clouds have drifted, in noise cells (see PixelClouds.hlsl)
    float sunHeight;     // how high the sun is: 1 straight up, 0 on the horizon, below 0 under it
    bool dirty;
    GUIStyle clockStyle, buttonStyle;

    void OnEnable() => Apply();
    void OnValidate() => dirty = true; // so dragging Hour in the Inspector updates the scene

    void OnDisable()
    {
        // Back to a plain night sky, with torches lit.
        Shader.SetGlobalVector("_SkySunDir", Vector4.zero);
        Shader.SetGlobalVector("_SkyMoonDir", Vector4.zero);
        Shader.SetGlobalFloat("_SkyDaylight", 0f);
        Shader.SetGlobalFloat("_CloudCover", 0f);
        Darkness = 1f;
        buttons = default;
    }

    void Update()
    {
        if (Application.isPlaying)
        {
            if (!paused) hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (minutesPerDay * 60f), 24f);

            // The wind blows mostly east, a little north. 14 tiles per noise cell, and it loops every 256 cells.
            wind.x = Mathf.Repeat(wind.x + windSpeed / 14f * Time.deltaTime, 256f);
            wind.y = Mathf.Repeat(wind.y + windSpeed / 14f * 0.3f * Time.deltaTime, 256f);

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.leftBracketKey.wasPressedThisFrame) StepHours(-1f);
            if (keyboard != null && keyboard.rightBracketKey.wasPressedThisFrame) StepHours(1f);
            Apply();
        }
        else if (dirty) Apply(); // in Edit mode, only when something changed
    }

    public void StepHours(float hours)
    {
        hour = Mathf.Repeat(hour + hours, 24f);
        Apply();
    }

    // Sets the sky, light, ambient and fog for the current hour. Call it after changing settings from code.
    public void Apply()
    {
        dirty = false;

        // The sun goes once around the sky each day: rising in the east at 6:00, highest in the south at
        // noon, setting in the west at 18:00. The moon is always on the opposite side.
        float angle = (hour - 6f) / 24f * 360f;
        Vector3 sun = SkyDirection(angle), moon = SkyDirection(angle + 180f);
        sunHeight = sun.y;

        // 1 in daylight, 0 at night, fading while the sun is near the horizon.
        // (Near the horizon the sun's height changes about 0.23 per hour, so these spread over a few hours:
        // golden light at 17:00, sunset at 18:00, dusk at 19:00, night by 20:00, and the same at dawn.)
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.3f, sun.y));
        float sunset = Mathf.Clamp01(1f - Mathf.Abs(sun.y + 0.03f) / 0.35f); // 1 with the sun right at the horizon
        Darkness = 1f - daylight;

        // One directional light plays both parts: the sun while it's up, then the moon. Each fades out
        // as it reaches the horizon, so the switch happens while it's too dim to notice.
        if (skyLight)
        {
            bool sunUp = sun.y > 0f;
            Vector3 from = sunUp ? sun : moon;
            skyLight.transform.rotation = Quaternion.LookRotation(-ShadowDirection(from));
            skyLight.color = sunUp ? Color.Lerp(sunsetLight, sunLight, Mathf.InverseLerp(0.05f, 0.35f, sun.y)) : moonLight;
            skyLight.intensity = (sunUp ? sunIntensity : moonIntensity) * Mathf.SmoothStep(0f, 1f, from.y / 0.15f);
        }

        // The light in the shadows: dark blue at night, purple at twilight, bright by day.
        Color ambient = Color.Lerp(Color.Lerp(nightAmbient, dayAmbient, daylight), twilightAmbient, sunset * 0.5f);
        RenderSettings.ambientLight = ambient;
        var probe = new SphericalHarmonicsL2(); // what the shaders actually read the ambient light from
        probe.AddAmbientLight(ambient);
        RenderSettings.ambientProbe = probe;

        // Fog takes the color of the sky at the horizon, so the land fades into the sky.
        if (sky)
        {
            Color fog = Color.Lerp(sky.horizonColor, sky.dayHorizon, daylight);
            RenderSettings.fogColor = Color.Lerp(fog, sky.sunsetColor, sunset * 0.5f);
        }

        // Tell the sky and ground shaders (w = 1 means "a cycle is running").
        Shader.SetGlobalVector("_SkySunDir", new Vector4(sun.x, sun.y, sun.z, 1f));
        Shader.SetGlobalVector("_SkyMoonDir", new Vector4(moon.x, moon.y, moon.z, 1f));
        Shader.SetGlobalFloat("_SkyDaylight", daylight);
        Shader.SetGlobalFloat("_SkySunset", sunset);
        Shader.SetGlobalFloat("_CloudCover", cloudCover);
        Shader.SetGlobalFloat("_CloudShadowStrength", cloudShadow);
        Shader.SetGlobalVector("_CloudWind", wind);
    }

    // Where in the sky the sun (or moon) is, 'angle' degrees along its daily path. 0 = rising in the east.
    static Vector3 SkyDirection(float angle)
    {
        float a = angle * Mathf.Deg2Rad;
        const float lean = 25f * Mathf.Deg2Rad; // the path leans south, so at noon the sun is 65 degrees up
        var overhead = new Vector3(0f, Mathf.Cos(lean), -Mathf.Sin(lean));
        return (Mathf.Cos(a) * Vector3.right + Mathf.Sin(a) * overhead).normalized;
    }

    // The direction the light comes from: the same as the sun or moon, but never lower than 15 degrees,
    // so shadows don't stretch to the edge of the world at sunrise and sunset.
    static Vector3 ShadowDirection(Vector3 skyDirection)
    {
        var flat = new Vector3(skyDirection.x, 0f, skyDirection.z).normalized;
        float elevation = Mathf.Max(Mathf.Asin(Mathf.Clamp(skyDirection.y, -1f, 1f)), 15f * Mathf.Deg2Rad);
        return flat * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
    }

    string Phase() => sunHeight > 0.15f ? "Day" : sunHeight < -0.1f ? "Night" : hour < 12f ? "Dawn" : "Dusk";

    // Is the mouse over the developer buttons? PlayerController checks, so clicking one doesn't walk you there.
    public static bool MouseOverButtons()
    {
        if (Mouse.current == null || buttons.width <= 0f) return false;
        Vector2 mouse = Mouse.current.position.ReadValue();
        return buttons.Contains(new Vector2(mouse.x, Screen.height - mouse.y)); // GUI counts y from the top
    }

    // The developer buttons, top right. Only in the Editor and development builds.
    void OnGUI()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!Application.isPlaying) return;
        int fontSize = Mathf.Max(12, Screen.height / 50); // scales with the window, like the low power badge
        clockStyle ??= new GUIStyle(GUI.skin.box) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        buttonStyle ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
        clockStyle.fontSize = buttonStyle.fontSize = fontSize;
        clockStyle.normal.textColor = new Color(1f, 0.9f, 0.6f);

        float height = fontSize * 2f, gap = fontSize * 0.4f;
        float clockWidth = fontSize * 7f, buttonWidth = fontSize * 3.6f;
        float x = Screen.width - (clockWidth + 3f * (buttonWidth + gap)) - gap, y = gap;
        buttons = new Rect(x, y, clockWidth + 3f * (buttonWidth + gap), height);

        int minutes = Mathf.FloorToInt(hour * 60f);
        GUI.Box(new Rect(x, y, clockWidth, height), $"{minutes / 60:00}:{minutes % 60:00}  {Phase()}", clockStyle);
        x += clockWidth + gap;
        if (GUI.Button(new Rect(x, y, buttonWidth, height), "-1 h", buttonStyle)) StepHours(-1f);
        x += buttonWidth + gap;
        if (GUI.Button(new Rect(x, y, buttonWidth, height), "+1 h", buttonStyle)) StepHours(1f);
        x += buttonWidth + gap;
        if (GUI.Button(new Rect(x, y, buttonWidth, height), paused ? "Play" : "Pause", buttonStyle)) paused = !paused;
#endif
    }
}
