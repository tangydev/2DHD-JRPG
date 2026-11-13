// Lighting that looks like pixel art, used by the sprites, the ground and the rocks.
//
// Three tricks on top of normal lighting:
//  1. Pixel-snapped light. Lighting is worked out once per *art pixel* (at its center), so every art
//     pixel gets one flat color instead of a smooth gradient running across it.
//  2. Light steps. Torch light is rounded down into a few brightness steps, so light pools have crisp
//     rings like hand-drawn pixel art, and it's capped so nothing near a torch blows out to white.
//  3. Rim light (sprites only). When a light is behind a sprite, the sprite's edge pixels facing that
//     light glow, drawing a thin outline of light around the silhouette.
Shader "2DHD/PixelLit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5

        [Header(Pixel Lighting)]
        [Toggle(_WORLD_PIXELS)] _WorldPixels ("World Pixels (ground and 3D objects)", Float) = 0
        _PixelsPerUnit ("World Pixels Per Unit", Float) = 16
        _LightSteps ("Light Steps Per Unit Brightness", Float) = 4
        _MaxLight ("Max Torch Brightness", Float) = 1.2
        _RimStrength ("Rim Light", Float) = 1
        _Glow ("Glow (lights itself, for Bloom)", Float) = 0
        [ToggleOff] _ReceiveShadows ("Receive Shadows", Float) = 1

        // Art pixels across the whole texture. PixelSprite and SurfaceTexture set this.
        [HideInInspector] _ArtSize ("Art Size", Vector) = (1, 1, 0, 0)
        // 1 = depth like an upright card (camera-facing sprites), 0 = real depth (flat sprites). PixelSprite sets this.
        [HideInInspector] _StandUp ("Stand Up", Float) = 1
        // How far up another sprite this one sits, along its lean (0 = on the ground). PixelSprite sets this.
        [HideInInspector] _RaisedBy ("Raised By", Float) = 0
        // 1 = solid, lower = see-through (a dither pattern skips some pixels). PixelSprite sets this.
        [HideInInspector] _Fade ("Fade", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off // double-sided, so sprites and their shadow twins work from any angle

        HLSLINCLUDE
        // Every pass cuts out see-through pixels. This must come BEFORE the include: URP's cutout helper
        // checks for it while Core.hlsl is being read, so defining it afterwards is too late (shadows
        // and depth would then come out as solid rectangles).
        #define _ALPHATEST_ON 1

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            float _PixelsPerUnit;
            half _LightSteps;
            half _MaxLight;
            half _RimStrength;
            half _Glow;
            float4 _ArtSize;
            half _StandUp;
            float _RaisedBy;
            half _Fade;
        CBUFFER_END

        // Declares _BaseMap and the Alpha() helper that URP's shadow and depth passes use.
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        // Sprites lean back to face the camera, so when it looks down steeply their top half reaches back
        // into a cliff or hill behind them and gets cut off. Instead of its real depth, every pixel gets
        // the depth it would have if the sprite were an upright card standing at its feet. The sprite looks
        // exactly the same, but it hides and gets hidden like a real standing figure: its feet are as far
        // away as the ground they stand on, and its head is closer, so it rises above a ledge behind it.
        // (Shadows are unaffected: they come from the shadow twin, which uses the ShadowCaster pass.)
        // See-through without real transparency: skip some of the pixels in a 4x4 checker-like pattern
        // ("dithering"). At _Fade 0.5 every other pixel is drawn, so you see through the gaps. The sprite stays
        // alpha-clipped, so it still sorts correctly against everything else. positionCS is the screen pixel.
        static const half Dither4x4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        void FadeClip(float4 positionCS)
        {
            uint2 p = uint2(positionCS.xy) % 4;
            clip(_Fade - (Dither4x4[p.y * 4 + p.x] + 0.5) / 16.0);
        }

        float4 StandingDepth(float4 positionCS, float3 positionWS)
        {
        #if defined(_WORLD_PIXELS)
            return positionCS; // ground and 3D objects keep their real depth
        #else
            if (_StandUp < 0.5) return positionCS; // flat sprites (like lily pads) keep their real depth

            float3 camera = _WorldSpaceCameraPos;
            float3 feet = TransformObjectToWorld(float3(0.0, -0.5, 0.0)); // a Quad's bottom edge
            feet -= normalize(UNITY_MATRIX_M._m01_m11_m21) * _RaisedBy;   // for sprites attached partway up another (a torch's flame)
            float3 forward = GetViewForwardDir();
            float3 facing = -normalize(float3(forward.x, 0.0, forward.z)); // the card is upright and faces the camera

            // Follow the ray from the camera through this corner of the quad until it meets the card.
            float3 ray = positionWS - camera;
            float t = dot(feet - camera, facing) / dot(ray, facing);
            t = max(t, _ProjectionParams.y * 2.0 / dot(ray, forward)); // never closer than the camera's near plane
            float3 onCard = camera + ray * t - normalize(ray) * 0.05;  // a hair closer, so the ground at the feet can't flicker over them

            float4 cardCS = TransformWorldToHClip(onCard);
            positionCS.z = cardCS.z / cardCS.w * positionCS.w; // same place on screen, the card's depth
            return positionCS;
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _WORLD_PIXELS
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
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
                float3 localUnits : TEXCOORD3; // position in the object's own axes, measured in world units
                float3 normalOS : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            float3 ObjectScale()
            {
                return float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = StandingDepth(TransformWorldToHClip(output.positionWS), output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.localUnits = input.positionOS.xyz * ObjectScale();
                output.normalOS = input.normalOS;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Sprites: the world position of the center of the art pixel at this uv.
            // A Unity Quad's corners sit at -0.5..0.5 while its UVs go 0..1, so quad position = uv - 0.5.
            float3 SpritePixel(float2 uv, out float2 centerUV)
            {
                centerUV = (floor(uv * _ArtSize.xy) + 0.5) / _ArtSize.xy;
                float2 quadUV = (centerUV - _BaseMap_ST.zw) / _BaseMap_ST.xy; // undo the sprite-sheet frame offset
                return TransformObjectToWorld(float3(quadUV - 0.5, 0.0));
            }

            // Ground and 3D objects: lay the texture onto each face in a grid of _PixelsPerUnit pixels per unit
            // ("box mapping"), so its pixels match the sprites' however the object is scaled.
            // Gives back the uv to sample, and returns the world position of the center of the art pixel.
            float3 WorldPixel(float3 localUnits, float3 normalOS, out float2 uv)
            {
                // Which axis the face points along: 1 on that axis, 0 on the other two.
                float3 n = abs(normalOS);
                float3 axis = n.x > n.y && n.x > n.z ? float3(1, 0, 0) : n.y > n.z ? float3(0, 1, 0) : float3(0, 0, 1);

                float2 faceUnits = axis.x > 0.5 ? localUnits.zy : axis.y > 0.5 ? localUnits.xz : localUnits.xy;
                uv = faceUnits * _PixelsPerUnit / _ArtSize.xy;

                // The pixel's center, without moving along the face's own axis (that would leave the surface).
                float3 center = (floor(localUnits * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                center = lerp(center, localUnits, axis);
                return TransformObjectToWorld(center / ObjectScale());
            }

            // Soft "wrapped" lighting: full when facing the light, half when side-on, zero from behind.
            // Flat sprites look better with this than with regular lighting, which goes dark too quickly.
            half3 Diffuse(Light light, float3 normalWS)
            {
                half wrap = saturate(dot(normalWS, light.direction) * 0.5 + 0.5);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation * wrap);
            }

            // Rounds the brightness down to a step (keeping the color), and caps it at _MaxLight.
            half3 Steps(half3 light)
            {
                half brightness = max(light.r, max(light.g, light.b));
                half stepped = min(floor(brightness * _LightSteps) / _LightSteps, _MaxLight);
                return light * (stepped / max(brightness, 0.0001));
            }

            // 1 if the texture is see-through at this uv.
            half Empty(float2 uv)
            {
                return step(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0).a, _Cutoff);
            }

            // How strongly this pixel's edge faces the light. 'empty' says which neighbors are see-through:
            // x = right, y = left, z = up, w = down.
            half RimEdge(half3 lightDirection, half4 empty)
            {
                // The light's direction across the sprite: x = toward the sprite's right, y = toward its top.
                float3 right = normalize(UNITY_MATRIX_M._m00_m10_m20);
                float3 up = normalize(UNITY_MATRIX_M._m01_m11_m21);
                float2 across = float2(dot(lightDirection, right), dot(lightDirection, up));

                // Light straight behind: 'across' is near zero, so every edge glows.
                // Light off to one side: mostly the edges on that side glow.
                half spread = 1.0 - length(across);
                half4 facing = saturate(half4(across.x, -across.x, across.y, -across.y) + spread);
                half4 edge = empty * facing;
                return max(max(edge.x, edge.y), max(edge.z, edge.w));
            }

            half3 RimLight(Light light, float3 viewDirWS, half4 empty)
            {
                // 0 when the light is in front of the sprite, faint beside it, full once it's behind.
                half behind = saturate((0.2 - dot(light.direction, viewDirWS)) / 0.8);
                return light.color * (light.distanceAttenuation * behind * RimEdge(light.direction, empty));
            }

            half4 frag(Varyings input) : SV_Target
            {
                FadeClip(input.positionCS); // see-through when near the player (PixelSprite)

                // Always use the side facing the camera (sprites are double-sided, and flipped ones face backwards).
                float3 normalWS = normalize(input.normalWS);
                if (dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)) < 0) normalWS = -normalWS;

                // Find where to sample the texture, and the center of the art pixel we're in.
                // Lighting is worked out at that center, so each art pixel gets one flat color.
            #if defined(_WORLD_PIXELS)
                float2 uv;
                float3 positionWS = WorldPixel(input.localUnits, input.normalOS, uv);
            #else
                float2 uv = input.uv;
                float2 centerUV;
                float3 positionWS = SpritePixel(uv, centerUV);

                // Which neighboring art pixels are see-through, for the rim light.
                float2 artPixel = 1.0 / _ArtSize.xy;
                half4 empty = half4(
                    Empty(centerUV + float2(artPixel.x, 0)), Empty(centerUV - float2(artPixel.x, 0)),
                    Empty(centerUV + float2(0, artPixel.y)), Empty(centerUV - float2(0, artPixel.y)));
            #endif

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                clip(albedo.a - _Cutoff);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);

                // Ambient light and the sun/moon (with its shadows).
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
                mainLight.shadowAttenuation *= CloudShadow(positionWS); // clouds drifting overhead (see PixelClouds.hlsl)
                half3 light = SampleSH(normalWS) + Diffuse(mainLight, normalWS);
                half3 torchLight = 0;
                half3 rim = 0;
            #if !defined(_WORLD_PIXELS)
                rim += RimLight(mainLight, viewDirWS, empty);
            #endif

                // Every other light: torches and so on.
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; // the light loop uses these two to find nearby lights
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();

                #if USE_CLUSTER_LIGHT_LOOP
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light extra = GetAdditionalLight(lightIndex, positionWS);
                    torchLight += Diffuse(extra, normalWS);
                    #if !defined(_WORLD_PIXELS)
                    rim += RimLight(extra, viewDirWS, empty);
                    #endif
                }
                #endif

                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, positionWS);
                    torchLight += Diffuse(extra, normalWS);
                    #if !defined(_WORLD_PIXELS)
                    rim += RimLight(extra, viewDirWS, empty);
                    #endif
                LIGHT_LOOP_END
            #endif

                half3 color = albedo.rgb * (light + Steps(torchLight) + _Glow);
                // The rim is added on top (not tinted by the texture), so even dark outline pixels light up.
                color += Steps(rim * _RimStrength);
                // Distant things fade into the night haze (Lighting > Environment > Fog).
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // The passes below reuse URP's own code. They only need _BaseMap, _BaseColor and _Cutoff from above.

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        // Depth is needed by depth of field (the tilt-shift blur).
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex SpriteDepthOnlyVertex
            #pragma fragment SpriteDepthOnlyFragment
            #pragma shader_feature_local _WORLD_PIXELS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"

            // URP's depth pass, plus the standing-card depth, so the tilt-shift blur sees sprites where they're drawn.
            Varyings SpriteDepthOnlyVertex(Attributes input)
            {
                Varyings output = DepthOnlyVertex(input);
                output.positionCS = StandingDepth(output.positionCS, TransformObjectToWorld(input.positionOS.xyz));
                return output;
            }

            // Skip the same pixels as the color pass, so blur and shadows-in-corners see through faded sprites too.
            half SpriteDepthOnlyFragment(Varyings input) : SV_TARGET
            {
                FadeClip(input.positionCS);
                return DepthOnlyFragment(input);
            }
            ENDHLSL
        }

        // Depth + normals is needed by the renderer's ambient occlusion (SSAO).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SpriteDepthNormalsVertex
            #pragma fragment SpriteDepthNormalsFragment
            #pragma shader_feature_local _WORLD_PIXELS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"

            Varyings SpriteDepthNormalsVertex(Attributes input)
            {
                Varyings output = DepthNormalsVertex(input);
                output.positionCS = StandingDepth(output.positionCS, TransformObjectToWorld(input.positionOS.xyz));
                return output;
            }

            void SpriteDepthNormalsFragment(Varyings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                FadeClip(input.positionCS);
            #ifdef _WRITE_RENDERING_LAYERS
                DepthNormalsFragment(input, outNormalWS, outRenderingLayers);
            #else
                DepthNormalsFragment(input, outNormalWS);
            #endif
            }
            ENDHLSL
        }
    }
}
