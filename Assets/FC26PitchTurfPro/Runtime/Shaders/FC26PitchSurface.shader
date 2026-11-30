Shader "FC26PitchTurfPro/FC26PitchSurface"
{
    Properties
    {
        [Header(Seamless Turf and Macro Noise Textures)]
        _BaseGrassMap ("Ground Turf Albedo (Stochastic Anti-Tile)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Ground Albedo Texture", Float) = 1
        [Normal] _GrassNormalMap ("Ground Turf Normal", 2D) = "bump" {}
        [Toggle] _UseGrassNormalMap ("Use Ground Normal Texture", Float) = 1
        _GrassMaskMap ("Ground Roughness(R) AO(G) Height(B)", 2D) = "white" {}
        [Toggle] _UseGrassMaskMap ("Use Ground Mask Map", Float) = 1
        _PitchMacroMap ("Full-Pitch Macro Dark/Light(RG) & Earthy Spots(B)", 2D) = "gray" {}
        [Toggle] _UsePitchMacroMap ("Use Full-Pitch Macro Variation Map", Float) = 1
        _TurfFlowGrainMap ("Directional Grass Fiber Flow/Swirl Map", 2D) = "bump" {}
        [Toggle] _UseTurfFlowMap ("Use Directional Grass Swirl Map", Float) = 1
        _PatternMaskMap ("Custom Stadium Crest / Pattern Mask (Optional)", 2D) = "black" {}
        [Toggle] _UsePatternMaskMap ("Use Custom Pattern Mask", Float) = 0
        _GroundTiling ("Ground Blade Tiling (Per Meter)", Float) = 0.72
        _NormalScale ("Ground Normal Strength", Range(0.0, 2.0)) = 0.85

        [Header(FC26 Multi Tone Grass and Earthy Patch Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.415, 0.576, 0.142, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.352, 0.514, 0.108, 1)
        _DarkPatchColor ("Macro Rich Dark Green Tint", Color) = (0.38, 0.42, 0.32, 1)
        _LightPatchColor ("Macro Fresh Light Green Tint", Color) = (0.52, 0.54, 0.40, 1)
        _EarthySpotColor ("Earthy-Yellow Dry Turf / Loam Spot Color", Color) = (0.45, 0.41, 0.15, 1)
        _MacroVariationStrength ("Macro Dark/Light Green Variation", Range(0.0, 1.0)) = 0.28
        _EarthyPatchStrength ("Earthy-Yellow Spot Intensity", Range(0.0, 1.0)) = 0.22
        _DryTipTint ("Chlorophyll Tip & SSS Tint", Color) = (0.52, 0.64, 0.20, 1)
        _ApronSurroundColor ("Outer Stadium Surround Color", Color) = (0.46, 0.31, 0.27, 1)

        [Header(FIFA Pitch Dimensions and Markings)]
        _PitchWidth ("FIFA Pitch Width (X, meters)", Float) = 68.0
        _PitchLength ("FIFA Pitch Length (Z, meters)", Float) = 105.0
        _ApronMargin ("Turf Apron Margin (meters)", Float) = 7.0
        _LineWidth ("Chalk Line Width (meters)", Range(0.06, 0.22)) = 0.12
        _ChalkColor ("Chalk Paint Color", Color) = (0.91, 0.94, 0.86, 1)
        _ChalkStrength ("Chalk Line Opacity", Range(0.0, 1.0)) = 0.68

        [Header(Mowing Stripes and View Dependent Fiber Grain)]
        _MowingPattern ("Mowing Pattern (0=Bands,1=Check,2=Ring,3=Diag)", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Albedo Contrast", Range(0.0, 0.5)) = 0.13
        _AnisoSheen ("Mowing Stripe View Sheen", Range(0.0, 1.0)) = 0.36
        _SwirlGrainWeight ("Grass Clump Orientation Swirl Weight", Range(0.0, 1.0)) = 0.52
        _ViewGrainShift ("Camera-Rotate Grass Texture Shift", Range(0.0, 1.0)) = 0.36
        _SpecSmoothness ("Fiber Specular Smoothness", Range(0.05, 0.75)) = 0.30
        _SubsurfaceScatter ("Sun Backlit SSS Strength", Range(0.0, 1.5)) = 0.48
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
            TEXTURE2D(_PitchMacroMap);      SAMPLER(sampler_PitchMacroMap);
            TEXTURE2D(_TurfFlowGrainMap);   SAMPLER(sampler_TurfFlowGrainMap);
            TEXTURE2D(_PatternMaskMap);     SAMPLER(sampler_PatternMaskMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _LushLightColor;
                half4 _LushDarkColor;
                half4 _DarkPatchColor;
                half4 _LightPatchColor;
                half4 _EarthySpotColor;
                half4 _DryTipTint;
                half4 _ApronSurroundColor;
                half4 _ChalkColor;

                float _UseBaseGrassMap;
                float _UseGrassNormalMap;
                float _UseGrassMaskMap;
                float _UsePitchMacroMap;
                float _UseTurfFlowMap;
                float _UsePatternMaskMap;
                float _GroundTiling;
                float _NormalScale;

                float _MacroVariationStrength;
                float _EarthyPatchStrength;

                float _PitchWidth;
                float _PitchLength;
                float _ApronMargin;
                float _LineWidth;
                float _ChalkStrength;

                int   _MowingPattern;
                float _StripeCount;
                float _StripeContrast;
                float _AnisoSheen;
                float _SwirlGrainWeight;
                float _ViewGrainShift;
                float _SpecSmoothness;
                float _SubsurfaceScatter;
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
                float insideMask = 1.0 - outsideMask;

                // 1. Mowing stripes & base mower roll direction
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

                // 2. Multi-scale Grass Fiber Orientation / Swirl Flow (for dynamic camera-rotation color shift!)
                float2 fiberDirLocal = mowerDirLocal;
                float clumpSheenMask = 1.0;
                if (_UseTurfFlowMap > 0.5)
                {
                    // Fine fibrous grass-tuft grain (~1.8m stochastic tile -> 5cm-25cm tufts!) + broad swirl (~9.5m)
                    float2 flowUV1 = pitchXZ * 0.55;
                    float2 flowUV2 = FC26RotateUV(pitchXZ * 0.105, 0.7986355, 0.6018150) + float2(0.41, 0.19);
                    half3 flow1 = FC26SampleStochasticGrad(_TurfFlowGrainMap, sampler_TurfFlowGrainMap, flowUV1, ddx(flowUV1), ddy(flowUV1)).rgb;
                    half3 flow2 = SAMPLE_TEXTURE2D(_TurfFlowGrainMap, sampler_TurfFlowGrainMap, flowUV2).rgb;
                    FC26EvalFiberSwirlFlow(flow1, flow2, mowerDirLocal, _SwirlGrainWeight * insideMask, fiberDirLocal, clumpSheenMask);
                }

                float3 mowerDirWS3 = mul((float3x3)unity_ObjectToWorld, float3(mowerDirLocal.x, 0.0, mowerDirLocal.y));
                float2 mowerDirWS = normalize(mowerDirWS3.xz + float2(1e-5, 1e-5));

                float3 fiberDirWS3 = mul((float3x3)unity_ObjectToWorld, float3(fiberDirLocal.x, 0.0, fiberDirLocal.y));
                float2 fiberDirWS = normalize(fiberDirWS3.xz + float2(1e-5, 1e-5));

                // 3. Mowing band base green
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float mowerGrain = dot(-viewXZ, mowerDirWS);
                float anisoShift = mowerGrain * _AnisoSheen * 0.22 * (1.0 - abs(V.y) * 0.50) * insideMask;

                float bandBlend = lerp(saturate(stripe01 + anisoShift), 0.5, outsideMask);
                half3 grassCol = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));

                // 4. Stochastic Anti-Tile Fine Blade Texture (ZERO grid repetition at ANY altitude!)
                float2 uvFine = pitchXZ * _GroundTiling;
                float2 ddxFine = ddx(uvFine);
                float2 ddyFine = ddy(uvFine);
                if (_UseBaseGrassMap > 0.5)
                {
                    half3 stochTex = FC26SampleStochasticGrad(_BaseGrassMap, sampler_BaseGrassMap, uvFine, ddxFine, ddyFine).rgb;
                    grassCol = FC26ApplyFineBladeTextureDetail(grassCol, stochTex, 1.0);
                }

                // 5. Full-Pitch Non-Repeating Dark Green / Light Green / Earthy-Yellow Spots!
                float earthySpotMask = 0.0;
                float macroLushness = 0.5;
                if (_UsePitchMacroMap > 0.5 && insideMask > 0.001)
                {
                    // Mapped 1:1 across the ENTIRE stadium pitch -> NEVER repeats across the field!
                    float2 fullSpan = float2(_PitchWidth + _ApronMargin * 2.0 + 8.0, _PitchLength + _ApronMargin * 2.0 + 8.0);
                    float2 macroUV01 = pitchXZ / max(fullSpan, float2(10.0, 10.0)) + 0.5;
                    // Secondary rotated non-commensurate detail layer (~27m) gives crisp close-up spot edges
                    float2 detailMacroUV = FC26RotateUV(pitchXZ * 0.037, 0.8746197, 0.4848096) + float2(0.23, 0.67);

                    half3 macroSample = SAMPLE_TEXTURE2D(_PitchMacroMap, sampler_PitchMacroMap, saturate(macroUV01)).rgb;
                    half3 detailMacro = SAMPLE_TEXTURE2D(_PitchMacroMap, sampler_PitchMacroMap, detailMacroUV).rgb;

                    FC26EvalMacroAndEarthyVariation(
                        pitchXZ, _PitchWidth, _PitchLength, _ApronMargin,
                        macroSample, detailMacro,
                        _MacroVariationStrength * insideMask, _EarthyPatchStrength * insideMask,
                        _DarkPatchColor.rgb, _LightPatchColor.rgb, _EarthySpotColor.rgb,
                        grassCol, earthySpotMask, macroLushness);
                }

                // 6. Dynamic View-Dependent Grass Fiber Color Shift (shifts light & dark as camera rotates!)
                if (insideMask > 0.001)
                {
                    grassCol = FC26ApplyViewDependentFiberShift(grassCol, V, fiberDirWS, clumpSheenMask, _ViewGrainShift * insideMask, earthySpotMask);
                }

                // 7. Roughness & Soft Canopy AO
                float roughness = lerp(1.0 - _SpecSmoothness, 0.85, earthySpotMask);
                roughness = lerp(roughness, 0.92, outsideMask);
                float ao = 1.0;
                if (_UseGrassMaskMap > 0.5)
                {
                    float aoDistFade = (1.0 - smoothstep(10.0, 22.0, camDist)) * insideMask;
                    half4 maskSample = FC26SampleStochasticGrad(_GrassMaskMap, sampler_GrassMaskMap, uvFine, ddxFine, ddyFine);
                    roughness = saturate(lerp(roughness, maskSample.r, 0.30 * aoDistFade));
                    ao = lerp(1.0, lerp(0.90, 1.0, maskSample.g), aoDistFade);
                }

                float2 tramplePush;
                float trampleCompress, contactAO;
                FC26EvalTrampling(input.positionWS, tramplePush, trampleCompress, contactAO);
                ao *= contactAO;

                // 8. Anti-aliased FIFA Law 1 Chalk Pitch Markings
                float fw = max(length(fwidth(pitchXZ)), 0.006);
                float chalkMask = FC26EvalChalkLineMask(pitchXZ, _PitchWidth, _PitchLength, _LineWidth, fw) * _ChalkStrength * insideMask;
                chalkMask *= (1.0 - earthySpotMask * 0.22);
                grassCol = lerp(grassCol, _ChalkColor.rgb, chalkMask);
                roughness = lerp(roughness, 0.82, chalkMask);

                grassCol = lerp(grassCol, _ApronSurroundColor.rgb, outsideMask);

                // 9. World Normal with Stochastic Normal Map + Swirl/Mower Fiber Tilt
                float3 N_up = normalize(input.normalWS);
                float3 T_ws = normalize(input.tangentWS.xyz);
                float3 B_ws = normalize(cross(N_up, T_ws) * input.tangentWS.w);

                float3 normalTS = float3(0.0, 0.0, 1.0);
                if (_UseGrassNormalMap > 0.5 && insideMask > 0.001)
                {
                    float normFade = (1.0 - smoothstep(10.0, 24.0, camDist)) * insideMask;
                    half4 packedN = FC26SampleStochasticGrad(_GrassNormalMap, sampler_GrassNormalMap, uvFine, ddxFine, ddyFine);
                    normalTS = UnpackNormalScale(packedN, _NormalScale * normFade);
                }

                // Physical normal tilt follows local grass fiber swirl + mower roll so sun lighting shifts dynamically too!
                float2 fiberTilt = fiberDirLocal * (0.11 * insideMask * (1.0 - earthySpotMask * 0.6));
                normalTS.xy += fiberTilt;
                normalTS = normalize(normalTS);

                float3 N = normalize(T_ws * normalTS.x + B_ws * normalTS.y + N_up * normalTS.z);

                // 10. Shared Unified FC26 Lighting
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half3 sh = max(SampleSH(N), half3(0.25, 0.30, 0.225));
                half3 ambient = grassCol * sh * ao;

                float2 effectiveFiberWS = fiberDirWS * insideMask;
                float groundSssMask = 0.48 * insideMask;
                half3 directLit = FC26ShadeTurfLightUnified(
                    mainLight, N, V, effectiveFiberWS, grassCol, _DryTipTint.rgb,
                    roughness, _SubsurfaceScatter, groundSssMask, earthySpotMask, chalkMask);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += FC26ShadeTurfLightUnified(
                        addLight, N, V, effectiveFiberWS, grassCol, _DryTipTint.rgb,
                        roughness, _SubsurfaceScatter, groundSssMask, earthySpotMask, chalkMask);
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
