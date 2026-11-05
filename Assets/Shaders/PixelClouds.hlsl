// Clouds, shared by the sky (PixelSky draws them overhead) and the ground shaders (PixelLit and
// PixelWater draw their shadows drifting across the land). Both use the same noise and the same
// amount of cover, so a cloudy sky means a cloudy-shadowed ground.
#ifndef PIXEL_CLOUDS_INCLUDED
#define PIXEL_CLOUDS_INCLUDED

// Set by DayNightCycle. Without one they're all 0: no clouds and no cloud shadows.
float _CloudCover;          // 0 = clear sky, 1 = overcast
float _CloudShadowStrength; // how much a cloud dims the sunlight on the ground
float4 _CloudWind;          // how far the clouds have drifted (xy), in noise cells

float CloudHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

// Smooth random bumps ("value noise"). It repeats every 'period' cells, so the sky panorama joins up
// seamlessly all the way around, and the drifting wind offset can loop without a jump.
float CloudValueNoise(float2 p, float period)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f); // ease in and out, so there are no creases between cells
    float2 j = i + 1.0;
    i -= period * floor(i / period); // wrap around (this works for negative numbers too)
    j -= period * floor(j / period);
    float a = CloudHash(i), b = CloudHash(float2(j.x, i.y)), c = CloudHash(float2(i.x, j.y)), d = CloudHash(j);
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// Big puffy shapes with smaller lumps on top. Roughly 0 to 1.
float CloudDensity(float2 p, float period)
{
    return CloudValueNoise(p, period) * 0.55
         + CloudValueNoise(p * 2.0, period * 2.0) * 0.3
         + CloudValueNoise(p * 4.0, period * 4.0) * 0.15;
}

// 0 = clear, 0.5 = the thin edge of a cloud, 1 = inside it. Two hard steps, so clouds look pixel-drawn.
float CloudCoverage(float density)
{
    if (_CloudCover <= 0.0) return 0.0;
    float threshold = 0.85 - 0.6 * _CloudCover;
    return step(threshold, density) * 0.5 + step(threshold + 0.06, density) * 0.5;
}

// How much sunlight gets past the clouds at a point (1 = all of it). Fed pixel-snapped positions,
// the shadows have pixel-sharp edges as they drift across the land.
float CloudShadow(float3 positionWS)
{
    float density = CloudDensity(positionWS.xz / 14.0 + _CloudWind.xy, 256.0);
    return 1.0 - _CloudShadowStrength * CloudCoverage(density);
}

#endif
