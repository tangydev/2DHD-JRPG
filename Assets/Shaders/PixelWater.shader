// Pixel-art water for ponds and waterfalls, drawn on a Quad by WaterSurface.cs.
// Like PixelLit, everything is worked out once per art pixel, and torch light comes in steps.
//  - Pond: the shape comes from a generated texture (see PixelArt.PondShape). Foam hugs the shore, the
//    water gets darker away from it, and short glints drift along the rows of pixels. Near torches
//    the glints turn bright orange, so the torch seems to shimmer on the water.
//  - Waterfall: every column of pixels falls at its own speed, in light and dark streaks, with a
//    white lip at the top and churning foam at the bottom.
Shader "2DHD/PixelWater"
{
    Properties
    {
        [HideInInspector] _BaseMap ("Pond Shape (set by WaterSurface)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_WATERFALL)] _Waterfall ("Waterfall", Float) = 0

        [Header(Colors)]
        _ShallowColor ("Shallow Water", Color) = (0.22, 0.52, 0.62, 1)
        _DeepColor ("Deep Water", Color) = (0.05, 0.16, 0.32, 1)
        _FoamColor ("Foam and Glints", Color) = (0.85, 0.95, 1, 1)
        _BankColor ("Muddy Bank", Color) = (0.24, 0.2, 0.16, 1)

        [Header(Motion)]
        _GlintAmount ("Glint Amount", Range(0, 1)) = 0.12
        _RippleSpeed ("Glint Drift (pixels per second)", Float) = 3
        _FallSpeed ("Fall Speed (pixels per second)", Float) = 24

        [Header(Lighting)]
        _LightSteps ("Light Steps Per Unit Brightness", Float) = 4
        _MaxLight ("Max Torch Brightness", Float) = 1.2
        _Glow ("Glow (lights itself)", Float) = 0

        // Art pixels across the Quad. WaterSurface sets this.
        [HideInInspector] _ArtSize ("Art Size", Vector) = (16, 16, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        // Must come before the include (see the note in PixelLit.shader).
        #define _ALPHATEST_ON 1

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _ShallowColor;
            half4 _DeepColor;
            half4 _FoamColor;
            half4 _BankColor;
            half _GlintAmount;
            float _RippleSpeed;
            float _FallSpeed;
            half _LightSteps;
            half _MaxLight;
            half _Glow;
            float4 _ArtSize;
        CBUFFER_END

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _WATERFALL
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "PixelClouds.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // A random-looking number from 0 to 1 that's always the same for the same input.
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // Short glints that drift along each row of pixels, like light catching ripples. 1 = glint.
            half Glint(float2 cell, float time, half chance)
            {
                float direction = fmod(cell.y, 2.0) < 1.0 ? 1.0 : -1.0;   // neighboring rows drift opposite ways
                float x = cell.x + floor(time * _RippleSpeed) * direction; // whole pixels, so glints move in pixel steps
                float segment = floor(x / 8.0);                            // each row is cut into 8-pixel segments...
                float blink = floor(time * 0.5 + Hash(float2(segment, cell.y)) * 7.0); // ...that switch on and off
                half on = step(Hash(float2(segment, cell.y + blink * 13.0)), chance);
                return on * step(x - segment * 8.0, 2.5);                  // a glint is 3 pixels long
            }

            // The same soft lighting and light steps as PixelLit.
            half3 Diffuse(Light light, float3 normalWS)
            {
                half wrap = saturate(dot(normalWS, light.direction) * 0.5 + 0.5);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation * wrap);
            }

            half3 Steps(half3 light)
            {
                half brightness = max(light.r, max(light.g, light.b));
                half stepped = min(floor(brightness * _LightSteps) / _LightSteps, _MaxLight);
                return light * (stepped / max(brightness, 0.0001));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = fmod(_Time.y, 600.0); // keeps the random patterns precise in long sessions

                // Which art pixel we're in. Everything below is worked out once per art pixel.
                float2 cell = floor(input.uv * _ArtSize.xy);
                float2 centerUV = (cell + 0.5) / _ArtSize.xy;
                float3 positionWS = TransformObjectToWorld(float3(centerUV - 0.5, 0.0)); // a Quad's position = uv - 0.5

                float3 normalWS = normalize(input.normalWS);
                if (dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)) < 0) normalWS = -normalWS;

                // --- Shape: cut away what isn't water ---
            #if defined(_WATERFALL)
                // Each column falls at its own speed, with its own streak length.
                float speed = _FallSpeed * (0.75 + 0.5 * Hash(float2(cell.x, 1.7)));
                float streakLength = 4.0 + floor(Hash(float2(cell.x, 5.3)) * 8.0);
                float fallen = cell.y + floor(time * speed); // sliding the pattern up by whole pixels...
                float segment = floor(fallen / streakLength);  // ...makes the streaks fall down
                bool streak = Hash(float2(cell.x, segment)) < 0.35;
                bool sideColumn = cell.x < 1.0 || cell.x >= _ArtSize.x - 1.0;
                clip(sideColumn && !streak ? -1.0 : 1.0);      // ragged edges that come and go
            #else
                // Red = distance from the shore, green = muddy bank, alpha = part of the pond.
                half4 shape = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, centerUV, 0);
                clip(shape.a - 0.5);
            #endif

                // --- Light: ambient, the moon (with shadows), and torches in steps ---
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
                mainLight.shadowAttenuation *= CloudShadow(positionWS); // clouds drifting overhead (see PixelClouds.hlsl)
                half3 light = SampleSH(normalWS) + Diffuse(mainLight, normalWS);
                half3 torchLight = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; // the light loop uses these two to find nearby lights
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();

                #if USE_CLUSTER_LIGHT_LOOP
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    torchLight += Diffuse(GetAdditionalLight(lightIndex, positionWS), normalWS);
                }
                #endif

                LIGHT_LOOP_BEGIN(lightCount)
                    torchLight += Diffuse(GetAdditionalLight(lightIndex, positionWS), normalWS);
                LIGHT_LOOP_END
            #endif
                half3 torch = Steps(torchLight);
                half torchBrightness = max(torch.r, max(torch.g, torch.b));

                // --- Color ---
                half3 surface = _ShallowColor.rgb; // the water's own color
                half shine = 0;                    // 0..1: how much this pixel shows foam/glint instead

            #if defined(_WATERFALL)
                if (streak) shine = 0.7;
                if (cell.y >= _ArtSize.y - 2.0) shine = 1;                           // white lip at the top
                if (cell.y < 4.0 && Hash(cell + floor(time * 8.0)) < 0.5) shine = 1; // churning foam at the bottom
            #else
                if (shape.g > 0.5)
                {
                    surface = _BankColor.rgb * (Hash(cell) < 0.15 ? 1.6 : 1.0); // muddy bank with a few pebbles
                }
                else
                {
                    float shore = shape.r * 16.0; // pixels from the shore
                    surface = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(floor(shore / 3.0) / 3.0)); // darker every 3 px
                    // Foam always touches the shore, and flickers on the next ring out.
                    bool foam = shore < 1.5 || (shore < 2.5 && Hash(cell + floor(time * 4.0)) < 0.35);
                    // More glints near torches, so their light seems to shimmer across the water.
                    shine = foam ? 1 : Glint(cell, time, _GlintAmount + torchBrightness * 0.3);
                }
            #endif

                surface *= _BaseColor.rgb;
                half3 lit = surface * (light + torch + _Glow);
                // Foam and glints catch the light, and reflect torches extra brightly (enough for Bloom).
                half3 sparkle = _FoamColor.rgb * (light + torch * 2.0 + _Glow);
                half3 color = lerp(lit, sparkle, shine);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // No ShadowCaster pass: water doesn't cast shadows. (It does receive them, above.)

        // Depth is needed by depth of field (the tilt-shift blur).
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
