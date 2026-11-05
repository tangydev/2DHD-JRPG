// Skybox shader for PixelSky.cs. Night is the generated star panorama (some stars twinkle). Day, the
// sunrise/sunset glow, the sun, the moon and the clouds are drawn here, so they can change every frame
// as DayNightCycle turns the clock. Everything is worked out once per panorama pixel, so the whole sky
// stays chunky pixel art and moves in pixel steps.
// Without a DayNightCycle in the scene it's just the night sky.
Shader "Skybox/PixelSky"
{
    Properties
    {
        _MainTex ("Night Panorama (stars)", 2D) = "black" {}
        _TwinkleSpeed ("Twinkle Speed", Float) = 1.5
        _TwinkleAmount ("Twinkle Amount", Range(0, 1)) = 0.35

        [Header(Day)]
        _DayZenith ("Day Sky (top)", Color) = (0.25, 0.5, 0.9, 1)
        _DayHorizon ("Day Sky (horizon)", Color) = (0.7, 0.85, 0.95, 1)
        _SunsetColor ("Sunrise and Sunset", Color) = (1, 0.5, 0.25, 1)
        _Bands ("Color Steps", Float) = 8

        [Header(Sun and Moon)]
        _SunColor ("Sun", Color) = (1, 0.95, 0.7, 1)
        _SunSize ("Sun Size (degrees)", Float) = 2.5
        _MoonColor ("Moon", Color) = (0.98, 0.96, 0.86, 1)
        _MoonSize ("Moon Size (degrees)", Float) = 3

        [Header(Clouds)]
        _CloudDay ("Clouds by Day", Color) = (1, 1, 1, 1)
        _CloudNight ("Clouds by Night", Color) = (0.16, 0.17, 0.25, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "PixelClouds.hlsl"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _TwinkleSpeed;
            float _TwinkleAmount;
            float4 _DayZenith, _DayHorizon, _SunsetColor, _SunColor, _MoonColor, _CloudDay, _CloudNight;
            float _Bands, _SunSize, _MoonSize;

            // Set by DayNightCycle every frame. w = 1 means a cycle is running (all zero without one).
            float4 _SkySunDir;
            float4 _SkyMoonDir;
            float _SkyDaylight; // 1 in daylight, 0 at night
            float _SkySunset;   // 1 while the sun is right at the horizon

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz; // the skybox mesh is centered on the camera, so position = direction
                return o;
            }

            // The direction in the sky for a spot on the panorama (the reverse of the lookup in frag).
            float3 PanoramaDirection(float2 uv)
            {
                float yaw = (uv.x - 0.5) * 2.0 * UNITY_PI;
                float pitch = (uv.y - 0.5) * UNITY_PI;
                return float3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch));
            }

            float DegreesBetween(float3 a, float3 b)
            {
                return degrees(acos(clamp(dot(a, b), -1.0, 1.0)));
            }

            // The moon: a disc with a slightly smaller disc cut out of it, which leaves a crescent.
            bool InMoon(float3 dir, float3 moon)
            {
                if (dot(dir, moon) <= 0.0) return false;
                float3 right = normalize(cross(float3(0, 1, 0), moon));
                float3 up = cross(moon, right);
                float2 p = degrees(float2(dot(dir, right), dot(dir, up))); // degrees from the moon's center
                bool disc = length(p) < _MoonSize;
                bool shadow = length(p - _MoonSize * float2(0.35, 0.25)) < _MoonSize * 0.9;
                return disc && !shadow;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Which panorama pixel this is: x = compass direction, y = up/down.
                float3 d = normalize(i.dir);
                float2 uv = float2(atan2(d.x, d.z) / (2.0 * UNITY_PI) + 0.5, asin(d.y) / UNITY_PI + 0.5);
                float2 size = _MainTex_TexelSize.zw;
                float2 cell = floor(uv * size);
                float2 cellUV = (cell + 0.5) / size;
                float3 dir = PanoramaDirection(cellUV);
                bool checker = fmod(cell.x + cell.y, 2.0) < 1.0; // for dithering
                float elevation = (cellUV.y - 0.5) * 2.0;        // 0 at the horizon, 1 straight up

                // --- Night: the star panorama. Each star dims for a moment now and then, at its own rhythm ---
                float4 night = tex2Dlod(_MainTex, float4(uv, 0, 0));
                float id = night.a; // the "twinkle ID" (0 = steady)
                float cycle = frac(id * 13.7 + _Time.y * _TwinkleSpeed * (0.5 + id));
                float dim = step(0.8, cycle) * step(0.001, id) * _TwinkleAmount;
                float3 sky = night.rgb * (1.0 - dim);

                // --- Day: bands of blue, lightest at the horizon, dithered where two bands meet ---
                float bandPos = pow(abs(elevation), 0.6) * _Bands;
                float band = floor(bandPos);
                if (bandPos - band > 0.5 && checker) band += 1.0;
                float3 day = lerp(_DayHorizon.rgb, _DayZenith.rgb, saturate(band / _Bands));
                sky = lerp(sky, day, _SkyDaylight);

                if (_SkySunDir.w > 0.5)
                {
                    float3 sun = normalize(_SkySunDir.xyz);

                    // --- Sunrise and sunset: a warm glow low in the sky, strongest on the sun's side ---
                    float sunSide = dot(normalize(dir.xz + 0.0001), normalize(sun.xz + 0.0001)) * 0.5 + 0.5;
                    float glow = _SkySunset * saturate(1.0 - band / (_Bands * 0.6)) * (0.3 + 0.7 * sunSide);
                    sky = lerp(sky, _SunsetColor.rgb, floor(glow * 4.0) / 4.0); // in steps, like the light

                    // --- The sun: brighter than white, so Bloom makes it glow, with a dithered halo ---
                    float sunDistance = DegreesBetween(dir, sun);
                    if (sunDistance < _SunSize) sky = _SunColor.rgb * 3.0;
                    else if (sunDistance < _SunSize * 1.7 && checker) sky = lerp(sky, _SunColor.rgb, 0.5);
                }

                if (_SkyMoonDir.w > 0.5)
                {
                    // --- The moon: bright at night, faint by day, with a dithered halo at night ---
                    float3 moon = normalize(_SkyMoonDir.xyz);
                    if (InMoon(dir, moon)) sky = lerp(sky, _MoonColor.rgb, lerp(1.0, 0.35, _SkyDaylight));
                    else if (DegreesBetween(dir, moon) < _MoonSize * 1.6 && checker)
                        sky = lerp(sky, float3(0.3, 0.33, 0.42), 0.6 * (1.0 - _SkyDaylight));
                }

                // --- Clouds: blobs of noise, stretched sideways, low in the sky, drifting with the wind ---
                // (64 noise cells around the whole sky, so they join up seamlessly behind you.)
                float cloudBand = smoothstep(0.0, 0.05, elevation) * (1.0 - smoothstep(0.3, 0.45, elevation));
                float2 q = float2(cellUV.x * 64.0 + _CloudWind.x, cellUV.y * 40.0);
                float here = CloudCoverage(CloudDensity(q, 64.0) * cloudBand);
                if (here > 0.0)
                {
                    float2 below = q - float2(0.0, 40.0 / size.y); // the panorama pixel underneath this one
                    float under = CloudCoverage(CloudDensity(below, 64.0) * cloudBand);
                    float3 cloud = lerp(_CloudNight.rgb, _CloudDay.rgb, _SkyDaylight);
                    cloud = lerp(cloud, _SunsetColor.rgb * 1.1, _SkySunset * 0.5); // pink-orange at sunrise and sunset
                    if (here < 1.0) cloud *= 0.9;   // the thin edge
                    if (under <= 0.0) cloud *= 0.75; // a darker underside along the bottom
                    sky = cloud;
                }

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
}
