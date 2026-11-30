Shader "FC26PitchTurfPro/FC26PitchSurface"
{
    Properties
    {
        [Header(Seamless Turf Texture Slots)]
        _BaseGrassMap ("Ground Turf Albedo (Tileable)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Ground Albedo Texture", Float) = 1
        [Normal] _GrassNormalMap ("Ground Turf Normal (Tileable)", 2D) = "bump" {}
        [Toggle] _UseGrassNormalMap ("Use Ground Normal Texture", Float) = 1
        _GrassMaskMap ("Ground Roughness(R) AO(G) Height(B)", 2D) = "white" {}
        [Toggle] _UseGrassMaskMap ("Use Ground Mask Map", Float) = 1
        _PatternMaskMap ("Custom Stadium Crest / Pattern Mask (Optional)", 2D) = "black" {}
        [Toggle] _UsePatternMaskMap ("Use Custom Pattern Mask", Float) = 0
        _GroundTiling ("Ground Fine Tiling (Per Meter)", Float) = 0.74
        _NormalScale ("Ground Normal Strength", Range(0.0, 2.0)) = 0.75

        [Header(FC26 Grass Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.215, 0.495, 0.142, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.162, 0.410, 0.108, 1)
        _RootSoilColor ("Worn Loam Accent Color", Color) = (0.145, 0.185, 0.088, 1)
        _DryTipTint ("Chlorophyll Tip & SSS Tint", Color) = (0.34, 0.58, 0.18, 1)
        _ApronSurroundColor ("Outer Stadium Surround Color", Color) = (0.15, 0.17, 0.16, 1)

        [Header(FIFA Pitch Dimensions and Markings)]
        _PitchWidth ("FIFA Pitch Width (X, meters)", Float) = 68.0
        _PitchLength ("FIFA Pitch Length (Z, meters)", Float) = 105.0
        _ApronMargin ("Turf Apron Margin (meters)", Float) = 7.0
        _LineWidth ("Chalk Line Width (meters)", Range(0.06, 0.22)) = 0.12
        _ChalkColor ("Chalk Paint Color", Color) = (0.95, 0.97, 0.96, 1)
        _ChalkStrength ("Chalk Line Opacity", Range(0.0, 1.0)) = 0.94

        [Header(Mowing Stripes and Fiber Anisotropy)]
        _MowingPattern ("Mowing Pattern (0=Bands,1=Check,2=Ring,3=Diag)", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Albedo Contrast", Range(0.0, 0.5)) = 0.15
        _AnisoSheen ("Anisotropic View/Sun Sheen", Range(0.0, 1.0)) = 0.40
        _SpecSmoothness ("Fiber Specular Smoothness", Range(0.05, 0.75)) = 0.34
        _SubsurfaceScatter ("Sun Backlit SSS Strength", Range(0.0, 1.5)) = 0.58
        _WearIntensity ("Goalmouth & Pitch Wear Intensity", Range(0.0, 1.0)) = 0.20
        _MicroVelvetScale ("Macro Turf Nuance Scale", Range(1.0, 20.0)) = 4.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PitchVert
            #pragma fragment PitchFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FC26PitchCommon.hlsl"

            TEXTURE2D(_BaseGrassMap);       SAMPLER(sampler_BaseGrassMap);
            TEXTURE2D(_GrassNormalMap);     SAMPLER(sampler_GrassNormalMap);
            TEXTURE2D(_GrassMaskMap);       SAMPLER(sampler_GrassMaskMap);
            TEXTURE2D(_PatternMaskMap);     SAMPLER(sampler_PatternMaskMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _LushLightColor;
                half4 _LushDarkColor;
                half4 _RootSoilColor;
                half4 _DryTipTint;
                half4 _ApronSurroundColor;
                half4 _ChalkColor;
                float _UseBaseGrassMap;
                float _UseGrassNormalMap;
                float _UseGrassMaskMap;
                float _UsePatternMaskMap;
                float _GroundTiling;
                float _NormalScale;
                float _PitchWidth;
                float _PitchLength;
                float _ApronMargin;
                float _LineWidth;
                float _ChalkStrength;
                int   _MowingPattern;
                float _StripeCount;
                float _StripeContrast;
                float _AnisoSheen;
                float _SpecSmoothness;
                float _SubsurfaceScatter;
                float _WearIntensity;
                float _MicroVelvetScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionLS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings PitchVert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.positionLS = input.positionOS.xyz;
                o.normalWS = normInputs.normalWS;
                o.tangentWS = float4(normInputs.tangentWS, input.tangentOS.w);
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 PitchFrag(Varyings input) : SV_Target
            {
                float2 pitchXZ = input.positionLS.xz;
                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin;

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);

                float2 outsideDist = abs(pitchXZ) - float2(halfTotalW, halfTotalL);
                float outsideMask = smoothstep(-0.08, 0.08, max(outsideDist.x, outsideDist.y));

                // 1. Mowing stripes & physical mower lean direction
                float stripe01;
                float2 mowerDirLocal;
                FC26EvalMowingPattern(pitchXZ, _PitchWidth, _PitchLength, _StripeCount, _MowingPattern, stripe01, mowerDirLocal);

                if (_UsePatternMaskMap > 0.5)
                {
                    float2 pitchUV01 = float2(pitchXZ.x / max(_PitchWidth, 1.0) + 0.5, pitchXZ.y / max(_PitchLength, 1.0) + 0.5);
                    if (all(pitchUV01 >= 0.0) && all(pitchUV01 <= 1.0))
                    {
                        float customMask = SAMPLE_TEXTURE2D(_PatternMaskMap, sampler_PatternMaskMap, pitchUV01).r;
                        stripe01 = lerp(stripe01, 1.0 - stripe01, customMask);
                    }
                }

                float3 mowerDirWS3 = mul((float3x3)unity_ObjectToWorld, float3(mowerDirLocal.x, 0.0, mowerDirLocal.y));
                float2 mowerDirWS = normalize(mowerDirWS3.xz + float2(1e-5, 1e-5));

                // 2. View-dependent FC26 anisotropic mowing sheen (strictly inside grass apron!)
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float viewGrain = dot(-viewXZ, mowerDirWS);
                float anisoShift = viewGrain * _AnisoSheen * 0.20 * (1.0 - abs(V.y) * 0.55) * (1.0 - outsideMask);

                // 3. Base grass palette + very gentle large-scale stadium variation (3m-8m scale -> ZERO shimmer!)
                float macroPatch = FC26Fbm2(pitchXZ * 0.22);
                float bandBlend = lerp(saturate(stripe01 + anisoShift), 0.5, outsideMask);
                half3 grassCol = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));
                grassCol *= lerp(0.96, 1.04, macroPatch);

                // 4. Dual-scale rotated hardware-mipmapped Turf Texture (16x Aniso -> ZERO distance shimmer & ZERO grid tiling!)
                float2 uvFine = pitchXZ * _GroundTiling;
                float2 uvMacro = FC26RotateUV34(pitchXZ * (_GroundTiling * 0.29)) + float2(0.37, 0.71);

                if (_UseBaseGrassMap > 0.5)
                {
                    half3 fineTex = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, uvFine).rgb;
                    half3 macroTex = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, uvMacro).rgb;
                    grassCol = FC26ApplyGroundTextureDetail(grassCol, fineTex, macroTex, 1.0);
                }

                // 5. Gentle match-day wear (warm olive-loam, NEVER black!)
                float wear = FC26EvalTurfWear(pitchXZ, _PitchWidth, _PitchLength, _WearIntensity) * (1.0 - outsideMask);
                grassCol = lerp(grassCol, _RootSoilColor.rgb, wear * 0.35);

                // 6. Roughness & Soft Canopy AO (applied ONCE gently -> ZERO black spots!)
                float roughness = lerp(1.0 - _SpecSmoothness, 0.82, wear);
                roughness = lerp(roughness, 0.92, outsideMask);
                float ao = 1.0;
                if (_UseGrassMaskMap > 0.5)
                {
                    half4 maskFine = SAMPLE_TEXTURE2D(_GrassMaskMap, sampler_GrassMaskMap, uvFine);
                    half4 maskMacro = SAMPLE_TEXTURE2D(_GrassMaskMap, sampler_GrassMaskMap, uvMacro);
                    half4 maskSample = lerp(maskFine, maskMacro, 0.35);
                    roughness = saturate(lerp(roughness, maskSample.r, 0.35));
                    ao = lerp(0.88, 1.0, maskSample.g);
                }

                float2 tramplePush;
                float trampleCompress, contactAO;
                FC26EvalTrampling(input.positionWS, tramplePush, trampleCompress, contactAO);
                ao *= contactAO;

                // 7. Anti-aliased FIFA Law 1 Chalk Pitch Markings
                float fw = max(length(fwidth(pitchXZ)), 0.006);
                float chalkMask = FC26EvalChalkLineMask(pitchXZ, _PitchWidth, _PitchLength, _LineWidth, fw) * _ChalkStrength * (1.0 - outsideMask);
                chalkMask *= (1.0 - wear * 0.25);
                grassCol = lerp(grassCol, _ChalkColor.rgb, chalkMask);
                roughness = lerp(roughness, 0.82, chalkMask);

                grassCol = lerp(grassCol, _ApronSurroundColor.rgb, outsideMask);

                // 8. World Normal with Distance-Attenuated Mipmapped Normal Map + Mower Fiber Tilt
                float3 N_up = normalize(input.normalWS);
                float3 T_ws = normalize(input.tangentWS.xyz);
                float3 B_ws = normalize(cross(N_up, T_ws) * input.tangentWS.w);

                float3 normalTS = float3(0.0, 0.0, 1.0);
                if (_UseGrassNormalMap > 0.5)
                {
                    float normFade = (1.0 - smoothstep(10.0, 38.0, camDist)) * (1.0 - outsideMask);
                    float3 nFine = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormalMap, sampler_GrassNormalMap, uvFine), _NormalScale * normFade);
                    float3 nMacro = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormalMap, sampler_GrassNormalMap, uvMacro), _NormalScale * 0.45 * normFade);
                    normalTS = normalize(float3(nFine.xy + nMacro.xy * 0.5, nFine.z));
                }

                float2 mowerTilt = mowerDirLocal * (0.085 * (1.0 - outsideMask) * (1.0 - wear * 0.6));
                normalTS.xy += mowerTilt;
                normalTS = normalize(normalTS);

                float3 N = normalize(T_ws * normalTS.x + B_ws * normalTS.y + N_up * normalTS.z);

                // 9. Shared Unified FC26 Lighting (100% matched to 3D Grass Blades -> ZERO concentric rings!)
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half3 sh = max(SampleSH(N), half3(0.24, 0.29, 0.22));
                half3 ambient = grassCol * sh * ao;

                float2 effectiveMowerDirWS = mowerDirWS * (1.0 - outsideMask);
                float groundSssMask = 0.48 * (1.0 - outsideMask);
                half3 directLit = FC26ShadeTurfLightUnified(
                    mainLight, N, V, effectiveMowerDirWS, grassCol, _DryTipTint.rgb,
                    roughness, _SubsurfaceScatter, groundSssMask, wear, chalkMask);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += FC26ShadeTurfLightUnified(
                        addLight, N, V, effectiveMowerDirWS, grassCol, _DryTipTint.rgb,
                        roughness, _SubsurfaceScatter, groundSssMask, wear, chalkMask);
                }
                #endif

                half3 finalColor = ambient + directLit * contactAO;
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
                #else
                float3 lightDir = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
