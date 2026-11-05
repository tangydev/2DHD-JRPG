using UnityEngine;

// Makes a torch's light flicker like a flame. The light paints a pool of light on the ground, in steps
// (see the PixelLit shader), so the flicker makes the rings of the pool gently grow and shrink.
// Torches are lit from dusk until dawn (see DayNightCycle); without a day/night cycle they're always lit.
public class Torch : MonoBehaviour
{
    public Light flameLight;

    [Tooltip("How much the light's brightness wobbles (0 = steady).")]
    public float flicker = 0.15f;
    [Tooltip("How fast it wobbles.")]
    public float speed = 6f;

    float baseIntensity;
    float offset;
    FlameSprite flame;

    void Start()
    {
        baseIntensity = flameLight.intensity;
        offset = Random.value * 100f; // so torches don't all flicker in sync
        flame = GetComponentInChildren<FlameSprite>(true);
    }

    void Update()
    {
        // Fades in as it gets dark: off by day, fully lit once Darkness passes 0.6.
        float lit = Mathf.Clamp01((DayNightCycle.Darkness - 0.3f) / 0.3f);

        // Perlin noise gives a smooth random wobble between 0 and 1; turn it into -1..1.
        float n = Mathf.PerlinNoise(Time.time * speed, offset) * 2f - 1f;
        flameLight.intensity = baseIntensity * (1f + n * flicker) * lit;
        flameLight.enabled = lit > 0f;
        if (flame && flame.quad) flame.quad.enabled = lit > 0.05f;
    }
}
