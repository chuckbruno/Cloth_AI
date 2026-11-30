Shader "FC26PitchTurfPro/FC26PitchSurface"
{
    Properties
    {
        [Header(Custom Texture Slots Optional)]
        _BaseGrassMap ("Custom Ground Turf Albedo (Optional)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Custom Ground Albedo", Float) = 0
        [Normal] _GrassNormalMap ("Custom Ground Turf Normal (Optional)", 2D) = "bump" {}
        [Toggle] _UseGrassNormalMap ("Use Custom Ground Normal", Float) = 0
        _GrassMaskMap ("Custom Roughness(R) AO(G) Height(B) (Optional)", 2D) = "white" {}
        [Toggle] _UseGrassMaskMap ("Use Custom Mask Map", Float) = 0
        _PatternMaskMap ("Custom Stadium Crest / Pattern Mask (Optional)", 2D) = "black" {}
        [Toggle] _UsePatternMaskMap ("Use Custom Pattern Mask", Float) = 0
        _GroundTiling ("Custom Ground Texture Tiling (Per Meter)", Float) = 1.25
        _NormalScale ("Custom Normal Strength", Range(0.0, 2.5)) = 1.0

        [Header(FC26 Grass Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.165, 0.405, 0.125, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.118, 0.325, 0.095, 1)
        _RootSoilColor ("Deep Root & Worn Loam Color", Color) = (0.075, 0.068, 0.048, 1)
        _DryTipTint ("Subtle Ryegrass Shoot Tint", Color) = (0.28, 0.48, 0.16, 1)
        _ApronSurroundColor ("Outer Stadium Track / Surround Color", Color) = (0.09, 0.21, 0.11, 1)

        [Header(FIFA Pitch Dimensions and Markings)]
        _PitchWidth ("FIFA Pitch Width (X, meters)", Float) = 68.0
        _PitchLength ("FIFA Pitch Length (Z, meters)", Float) = 105.0
        _ApronMargin ("Turf Apron Margin (meters)", Float) = 7.0
        _LineWidth ("Chalk Line Width (meters)", Range(0.06, 0.22)) = 0.12
        _ChalkColor ("Chalk Paint Color", Color) = (0.94, 0.96, 0.95, 1)
        _ChalkStrength ("Chalk Line Opacity", Range(0.0, 1.0)) = 0.94

        [Header(Mowing Stripes and Fiber Anisotropy)]
        _MowingPattern ("Mowing Pattern (0=Bands,1=Check,2=Ring,3=Diag)", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Albedo Contrast", Range(0.0, 0.5)) = 0.16
        _AnisoSheen ("Anisotropic View/Sun Sheen", Range(0.0, 1.0)) = 0.42
        _SpecSmoothness ("Fiber Specular Smoothness", Range(0.05, 0.75)) = 0.32
        _SubsurfaceScatter ("Turf Velvet Backlight Glow", Range(0.0, 1.0)) = 0.35
        _WearIntensity ("Goalmouth & Pitch Wear Intensity", Range(0.0, 1.0)) = 0.26
        _MicroVelvetScale ("Procedural Turf Velvet Density", Range(10.0, 120.0)) = 55.0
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

            // Full URP Shadow & Lighting support (Main Cascaded + Soft + Screen + Additional Stadium Floodlights)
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

            // Procedural 3-layer parallax micro-shell thatch + fiber normal so even looking straight down
            // between 3D grass blades reveals dense layered short grass shoots instead of flat floor!
            void EvalProceduralTurfMicroDetail(float2 pitchXZ, float3 viewDirLS, float camDist, out float3 detailNormalTS, out float microAO, out float colorVar, out float shootHighlight)
            {
                float detailFade = 1.0 - smoothstep(10.0, 56.0, camDist);
                float parallaxFade = 1.0 - smoothstep(4.0, 22.0, camDist);

                // Parallax ray offset into virtual 2.2cm understory thatch
                float2 parallaxDir = (viewDirLS.xz / max(abs(viewDirLS.y), 0.28)) * (0.018 * parallaxFade);

                float2 uvBase = pitchXZ * (_MicroVelvetScale * 1.45);
                float s0 = FC26ValueNoise(uvBase - parallaxDir * 0.90);
                float s1 = FC26ValueNoise((uvBase - parallaxDir * 0.45) * 1.85 + float2(7.3, 13.1));
                float s2 = FC26ValueNoise(uvBase * 2.95 + float2(19.7, 4.9));

                // Layered micro-blade silhouette in understory
                float thatchCanopy = max(s0 * 0.65, max(s1 * 0.88, (s2 - 0.25) * 1.25));
                shootHighlight = saturate((s2 - 0.52) * 2.1) * parallaxFade;

                float macroPatch = FC26Fbm2(pitchXZ * 0.35);

                float hX = FC26ValueNoise(uvBase + float2(0.38, 0.0)) - s1;
                float hY = FC26ValueNoise(uvBase + float2(0.0, 0.38)) - s1;
                detailNormalTS = normalize(float3(-hX * 1.45 * detailFade, -hY * 1.45 * detailFade, 1.0));

                // Rich deep root pockets under 3D blades eliminate any "flat floor" impression
                microAO = lerp(1.0, lerp(0.42, 1.08, saturate(thatchCanopy)), detailFade * 0.92);
                colorVar = macroPatch;
            }

            half3 ShadeSingleLightTurf(
                Light light,
                float3 N,
                float3 V,
                float2 mowerDirWS,
                half3 albedo,
                float roughness,
                float ao,
                float wear)
            {
                float3 L = normalize(light.direction);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                float wrapNdl = saturate((dot(N, L) + 0.22) / 1.22);
                float shadow = light.shadowAttenuation * light.distanceAttenuation;

                // Anisotropic grass fiber specular: tilted mower fibers glint differently along vs against roll direction
                float3 fiberTangent = normalize(float3(mowerDirWS.x, 0.35, mowerDirWS.y));
                float tdh = dot(fiberTangent, H);
                float sinTH = sqrt(max(0.0, 1.0 - tdh * tdh));
                float specPower = exp2(lerp(3.0, 7.5, 1.0 - roughness));
                float anisoSpec = pow(sinTH, specPower) * (1.0 - roughness) * 0.22 * (1.0 - wear * 0.6);

                // Velvet grazing rim / backlit chlorophyll subsurface scatter (strictly gated by shadow!)
                float backLight = pow(saturate(dot(V, -L)), 3.0) * _SubsurfaceScatter * (1.0 - wear * 0.7);
                half3 sssCol = _DryTipTint.rgb * (backLight * 0.45);

                half3 direct = (albedo * wrapNdl + anisoSpec + sssCol) * light.color * shadow;
                return direct * lerp(0.88, 1.0, ao);
            }

            half4 PitchFrag(Varyings input) : SV_Target
            {
                float2 pitchXZ = input.positionLS.xz;
                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin;

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);

                // Check if outside grass apron (stadium technical surround border)
                float2 outsideDist = abs(pitchXZ) - float2(halfTotalW, halfTotalL);
                float outsideMask = smoothstep(-0.08, 0.08, max(outsideDist.x, outsideDist.y));

                // 1. Mowing stripes & physical mower lean direction
                float stripe01;
                float2 mowerDirLocal;
                FC26EvalMowingPattern(pitchXZ, _PitchWidth, _PitchLength, _StripeCount, _MowingPattern, stripe01, mowerDirLocal);

                // Optional custom stadium pattern / club crest mask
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

                // 2. View-dependent FC26 anisotropic mowing sheen (looking WITH mower bend = brighter glossy backs;
                //    looking AGAINST mower bend = deeper emerald shadow pockets between tips!)
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float viewGrain = dot(-viewXZ, mowerDirWS); // +1 looking along fiber bend, -1 looking into tips
                float anisoShift = viewGrain * _AnisoSheen * 0.22 * (1.0 - abs(V.y) * 0.55);

                // 3. Base grass palette + parallax understory shoots + subtle organic macro variation
                float3 viewDirLS = normalize(mul((float3x3)unity_WorldToObject, V));
                float3 procNormalTS;
                float microAO, macroVar, shootHighlight;
                EvalProceduralTurfMicroDetail(pitchXZ, viewDirLS, camDist, procNormalTS, microAO, macroVar, shootHighlight);

                float bandBlend = saturate(stripe01 + anisoShift);
                half3 grassCol = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));
                grassCol = lerp(grassCol * 0.90, grassCol * 1.08, macroVar);
                grassCol = lerp(grassCol, _DryTipTint.rgb, saturate((macroVar - 0.58) * 0.35 + shootHighlight * 0.28));

                // Optional Custom Ground Albedo Texture Slot
                float2 tiledUV = pitchXZ * _GroundTiling;
                if (_UseBaseGrassMap > 0.5)
                {
                    half3 texCol = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, tiledUV).rgb;
                    grassCol *= texCol * 1.65;
                }

                // 4. Match-day wear & soil peek
                float wear = FC26EvalTurfWear(pitchXZ, _PitchWidth, _PitchLength, _WearIntensity) * (1.0 - outsideMask);
                grassCol = lerp(grassCol, _RootSoilColor.rgb * 1.35, wear * 0.58);

                // 5. Roughness & AO (procedural + optional Custom Mask Map)
                float roughness = lerp(1.0 - _SpecSmoothness, 0.88, wear);
                float ao = microAO;
                if (_UseGrassMaskMap > 0.5)
                {
                    half4 maskSample = SAMPLE_TEXTURE2D(_GrassMaskMap, sampler_GrassMaskMap, tiledUV);
                    roughness = saturate(roughness * lerp(0.7, 1.3, maskSample.r));
                    ao *= maskSample.g;
                }

                // Interactive ball/player contact shadow so ball never looks like it floats
                float2 tramplePush;
                float trampleCompress, contactAO;
                FC26EvalTrampling(input.positionWS, tramplePush, trampleCompress, contactAO);
                ao *= contactAO;
                grassCol = lerp(grassCol, grassCol * 0.86, trampleCompress * 0.5);

                // 6. Anti-aliased FIFA Law 1 Chalk Pitch Markings
                float fw = max(length(fwidth(pitchXZ)), 0.005);
                float chalkMask = FC26EvalChalkLineMask(pitchXZ, _PitchWidth, _PitchLength, _LineWidth, fw) * _ChalkStrength * (1.0 - outsideMask);
                chalkMask *= (1.0 - wear * 0.32); // Slight chalk scuffing in worn goalmouth
                grassCol = lerp(grassCol, _ChalkColor.rgb, chalkMask);
                roughness = lerp(roughness, 0.82, chalkMask);

                // Outer surround border blend
                grassCol = lerp(grassCol, _ApronSurroundColor.rgb, outsideMask);

                // 7. World Normal with Mowing Fiber Tilt + Procedural/Custom Normal Map
                float3 N_up = normalize(input.normalWS);
                float3 T_ws = normalize(input.tangentWS.xyz);
                float3 B_ws = normalize(cross(N_up, T_ws) * input.tangentWS.w);

                float3 normalTS = procNormalTS;
                if (_UseGrassNormalMap > 0.5)
                {
                    float3 customN = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormalMap, sampler_GrassNormalMap, tiledUV), _NormalScale);
                    normalTS = normalize(float3(normalTS.xy + customN.xy, normalTS.z * customN.z));
                }

                // Subtle physical normal tilt from mower pass so directional sun highlights respond to mowing stripes!
                float2 mowerTilt = mowerDirLocal * (0.095 * (1.0 - outsideMask) * (1.0 - wear * 0.7));
                normalTS.xy += mowerTilt;
                normalTS = normalize(normalTS);

                float3 N = normalize(T_ws * normalTS.x + B_ws * normalTS.y + N_up * normalTS.z);

                // 8. Full URP Lighting + Cascaded Soft Shadows + Additional Stadium Lights
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half3 ambientSH = SampleSH(N);
                // Enrich shadow ambient slightly toward cool sky-emerald so shadows on turf look rich like Frostbite FC26
                half3 ambient = grassCol * ambientSH * ao;

                half3 directLit = ShadeSingleLightTurf(mainLight, N, V, mowerDirWS, grassCol, roughness, ao, wear);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += ShadeSingleLightTurf(addLight, N, V, mowerDirWS, grassCol, roughness, ao, wear);
                }
                #endif

                half3 finalColor = (ambient + directLit) * lerp(0.65, 1.0, microAO);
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
