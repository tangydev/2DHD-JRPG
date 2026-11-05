using UnityEngine;

// Fades a light and/or a particle effect in at night and out by day (see DayNightCycle).
// The fireflies, the pond's glow and the slime's glow use it. Put it on the same object as the
// Light or ParticleSystem.
public class NightOnly : MonoBehaviour
{
    Light nightLight;
    ParticleSystem particles;
    float fullIntensity, fullRate;

    void Start()
    {
        nightLight = GetComponent<Light>();
        particles = GetComponent<ParticleSystem>();
        if (nightLight) fullIntensity = nightLight.intensity;
        if (particles) fullRate = particles.emission.rateOverTimeMultiplier;
    }

    void Update()
    {
        float night = DayNightCycle.Darkness;
        if (nightLight)
        {
            nightLight.intensity = fullIntensity * night;
            nightLight.enabled = night > 0.01f;
        }
        if (particles)
        {
            var emission = particles.emission; // new ones stop appearing by day; the last few drift away
            emission.rateOverTimeMultiplier = fullRate * night;
        }
    }
}
