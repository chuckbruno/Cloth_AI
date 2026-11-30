Shader "FC26PitchTurfPro/FC26GrassBlades"
{
    Properties
    {
        [Header(Custom Blade and Synced Pitch Textures)]
        _BladeAlbedoAlphaMap ("Custom Blade Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [Toggle] _UseBladeTexture ("Use Custom Blade Texture", Float) = 0
        _AlphaCutoff ("Custom Texture Alpha Cutoff", Range(0.05, 0.9)) = 0.35
        [Normal] _BladeNormalMap ("Custom Blade Normal Map (Optional)", 2D) = "bump" {}
        [Toggle] _UseBladeNormalMap ("Use Custom Blade Normal Map", Float) = 0
        _BaseGrassMap ("Ground Turf Albedo (Synced)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Ground Albedo Sync", Float) = 1
        _PitchMacroMap ("Full-Pitch Macro Dark/Light(RG) & Earthy Spots(B)", 2D) = "gray" {}
        [Toggle] _UsePitchMacroMap ("Use Full-Pitch Macro Variation Map", Float) = 1
        _TurfFlowGrainMap ("Directional Grass Fiber Flow/Swirl Map", 2D) = "bump" {}
        [Toggle] _UseTurfFlowMap ("Use Directional Grass Swirl Map", Float) = 1
        _GroundTiling ("Ground Tiling", Float) = 0.72

        [Header(FC26 Multi Tone Grass and Earthy Patch Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.415, 0.576, 0.142, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.352, 0.514, 0.108, 1)
        _DarkPatchColor ("Macro Rich Dark Green Tint", Color) = (0.38, 0.42, 0.32, 1)
        _LightPatchColor ("Macro Fresh Light Green Tint", Color) = (0.52, 0.54, 0.40, 1)
        _EarthySpotColor ("Earthy-Yellow Dry Turf / Loam Spot Color", Color) = (0.45, 0.41, 0.15, 1)
        _MacroVariationStrength ("Macro Dark/Light Green Variation", Range(0.0, 1.0)) = 0.28
        _EarthyPatchStrength ("Earthy-Yellow Spot Intensity", Range(0.0, 1.0)) = 0.22
        _DryTipTint ("Chlorophyll Tip & SSS Tint", Color) = (0.52, 0.64, 0.20, 1)
        _ChalkColor ("Chalk Paint Color", Color) = (0.91, 0.94, 0.86, 1)
        _ChalkStrength ("Chalk Paint Strength", Range(0.0, 1.0)) = 0.68

        [Header(Grass Blade Dimensions and Upright Posture)]
        _BladeHeight ("Stadium Grass Height (meters)", Range(0.02, 0.14)) = 0.058
        _BladeWidthScale ("Blade Width Multiplier", Range(0.3, 3.5)) = 1.18
        _HeightVariance ("Clump Height Randomness", Range(0.0, 0.6)) = 0.22
        _MowingBend ("Mower & Swirl Physical Lean", Range(0.0, 0.8)) = 0.13
        _NaturalDroop ("Blade Natural Curve", Range(0.0, 0.8)) = 0.11
        _MeshReferenceHeight ("Source Mesh Height Normalization", Float) = 1.0
        _MeshMinY ("Source Mesh Min Y", Float) = 0.0
        _IsProceduralPatch ("Is Procedural Micro-Sod Patch", Float) = 1.0

        [Header(Shading Shadows and View Dependent Fiber Grain)]
        _RootAOStrength ("3D Blade Crevice Contrast", Range(0.0, 0.6)) = 0.30
        _BladeShadowOpacity ("Self-Cast Shadow Soft Opacity", Range(0.05, 0.85)) = 0.28
        _SpecSmoothness ("Blade Specular Smoothness", Range(0.05, 0.85)) = 0.30
        _AnisoSheen ("Mowing Stripe View Sheen", Range(0.0, 1.0)) = 0.36
        _SwirlGrainWeight ("Grass Clump Orientation Swirl Weight", Range(0.0, 1.0)) = 0.52
        _ViewGrainShift ("Camera-Rotate Grass Texture Shift", Range(0.0, 1.0)) = 0.36
        _SubsurfaceScatter ("Sun Backlit Chlorophyll SSS", Range(0.0, 1.5)) = 0.48

        [Header(Wind Breeze)]
        _WindSpeed ("Stadium Breeze Speed", Range(0.0, 6.0)) = 1.55
        _WindStrength ("Stadium Breeze Amplitude", Range(0.0, 0.06)) = 0.008
        _WindWaveScale ("Wind Gust Frequency", Float) = 0.45

        [Header(Pitch Sync and Ring Instancing)]
        _PitchWidth ("FIFA Pitch Width", Float) = 68.0
        _PitchLength ("FIFA Pitch Length", Float) = 105.0
        _ApronMargin ("Turf Apron Margin", Float) = 7.0
        _LineWidth ("Chalk Line Width", Float) = 0.12
        _MowingPattern ("Mowing Pattern", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Contrast", Float) = 0.13

        _RingGridSide ("Ring Grid Side Count", Int) = 336
        _RingCellSpacing ("Ring Cell Spacing", Float) = 0.056
        _RingInnerRadius ("Ring Inner Radius", Float) = 0.0
        _RingOuterRadius ("Ring Outer Radius", Float) = 9.2
        _RingCoverageWidthBoost ("Ring Coverage Width Boost", Float) = 1.0
        _IsOuterMostRing ("Is Outer-Most Horizon Ring", Float) = 0.0
        _EnableShaderFrustumCull ("Enable GPU Frustum Cull", Float) = 1.0
        _FrustumMinCos ("Camera Cone Min Cosine", Float) = 0.35
        _RenderCameraPosWS ("Render Camera Pos WS", Vector) = (0, 2, -10, 1)
        _RenderCameraFwdWS ("Render Camera Fwd WS", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "DisableBatching" = "True"
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassVert
            #pragma fragment GrassFrag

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

            TEXTURE2D(_BladeAlbedoAlphaMap); SAMPLER(sampler_BladeAlbedoAlphaMap);
            TEXTURE2D(_BladeNormalMap);      SAMPLER(sampler_BladeNormalMap);
            TEXTURE2D(_BaseGrassMap);        SAMPLER(sampler_BaseGrassMap);
            TEXTURE2D(_PitchMacroMap);       SAMPLER(sampler_PitchMacroMap);
            TEXTURE2D(_TurfFlowGrainMap);    SAMPLER(sampler_TurfFlowGrainMap);

            CBUFFER_START(UnityPerMaterial)
                half4  _LushLightColor;
                half4  _LushDarkColor;
                half4  _DarkPatchColor;
                half4  _LightPatchColor;
                half4  _EarthySpotColor;
                half4  _DryTipTint;
                half4  _ChalkColor;
                float4 _RenderCameraPosWS;
                float4 _RenderCameraFwdWS;

                float  _UseBladeTexture;
                float  _AlphaCutoff;
                float  _UseBladeNormalMap;
                float  _UseBaseGrassMap;
                float  _UsePitchMacroMap;
                float  _UseTurfFlowMap;
                float  _GroundTiling;

                float  _MacroVariationStrength;
                float  _EarthyPatchStrength;

                float  _BladeHeight;
                float  _BladeWidthScale;
                float  _HeightVariance;
                float  _MowingBend;
                float  _NaturalDroop;
                float  _MeshReferenceHeight;
                float  _MeshMinY;
                float  _IsProceduralPatch;

                float  _RootAOStrength;
                float  _BladeShadowOpacity;
                float  _SpecSmoothness;
                float  _AnisoSheen;
                float  _SwirlGrainWeight;
                float  _ViewGrainShift;
                float  _SubsurfaceScatter;

                float  _WindSpeed;
                float  _WindStrength;
                float  _WindWaveScale;

                float  _PitchWidth;
                float  _PitchLength;
                float  _ApronMargin;
                float  _LineWidth;
                float  _ChalkStrength;
                int    _MowingPattern;
                float  _StripeCount;
                float  _StripeContrast;

                int    _RingGridSide;
                float  _RingCellSpacing;
                float  _RingInnerRadius;
                float  _RingOuterRadius;
                float  _RingCoverageWidthBoost;
                float  _IsOuterMostRing;
                float  _EnableShaderFrustumCull;
                float  _FrustumMinCos;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                half4  color      : COLOR;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS    : SV_POSITION;
                float3 positionWS    : TEXCOORD0;
                float3 positionLS    : TEXCOORD1;
                float3 groundUpWS    : TEXCOORD2;
                float4 uvAndClose    : TEXCOORD3; // xy = uv, z = height01, w = closeDetailFade
                float4 turfData      : TEXCOORD4; // x = stripe01, y = chalkMask, z = clumpRand, w = contactAO
                float4 mowerAndFiber : TEXCOORD5; // xy = mowerDirWS, zw = fiberDirWS
                float2 sheenAndFog   : TEXCOORD6; // x = clumpSheenMask, y = fogFactor
            };

            bool ComputeGrassInstanceVertex(
                Attributes input,
                out float3 outPosWS,
                out float3 outRootLS,
                out float3 outGroundUpWS,
                out float  outHeight01,
                out float  outCloseDetailFade,
                out float  outStripe01,
                out float  outChalkMask,
                out float  outClumpRand,
                out float  outContactAO,
                out float2 outMowerDirWS,
                out float2 outFiberDirWS,
                out float  outClumpSheenMask)
            {
                outPosWS = 0;
                outRootLS = 0;
                outGroundUpWS = float3(0, 1, 0);
                outHeight01 = 0;
                outCloseDetailFade = 0;
                outStripe01 = 0.5;
                outChalkMask = 0;
                outClumpRand = 0.5;
                outContactAO = 1.0;
                outMowerDirWS = float2(0, 1);
                outFiberDirWS = float2(0, 1);
                outClumpSheenMask = 1.0;

                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;

                float camHeight = abs(camPosLS.y);
                float altitudeFade = 1.0 - smoothstep(26.0, 54.0, camHeight);
                if (altitudeFade <= 0.005)
                {
                    return false;
                }

                uint gridN = max((uint)_RingGridSide, 2u);
                float spacing = max(_RingCellSpacing, 0.015);
                float2 anchorCell = floor(camPosLS.xz / spacing);

                int halfN = (int)(gridN >> 1);
                int ix = (int)(input.instanceID % gridN) - halfN;
                int iz = (int)(input.instanceID / gridN) - halfN;
                float2 cellIndex = anchorCell + float2(ix, iz);

                float3 rnd = FC26Hash32(cellIndex);
                float jitterScale = (_IsProceduralPatch > 0.5) ? 0.38 : 0.92;
                float2 cellCenterXZ = (cellIndex + (rnd.xy - 0.5) * jitterScale) * spacing;

                float patchAngle = rnd.z * 6.2831853;
                float s, c;
                sincos(patchAngle, s, c);

                float2 bladeScatterOffsetXZ = float2(0.0, 0.0);
                float bladeHash = input.color.r;
                float bladeLocalHeightMult = 1.0;
                if (_IsProceduralPatch > 0.5)
                {
                    float2 rawScatter = input.uv1.xy;
                    bladeScatterOffsetXZ = float2(
                        rawScatter.x * c - rawScatter.y * s,
                        rawScatter.x * s + rawScatter.y * c) * spacing;
                    bladeHash = input.uv1.z;
                    bladeLocalHeightMult = max(0.75, input.uv1.w);
                }

                float2 rootPitchXZ = cellCenterXZ + bladeScatterOffsetXZ;

                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin - 0.06;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin - 0.06;
                if (abs(rootPitchXZ.x) > halfTotalW || abs(rootPitchXZ.y) > halfTotalL)
                {
                    return false;
                }

                // Evaluate distance at exact blade root with subtle world-locked organic perturbation
                // so Ring 0 outer edge and Ring 1 inner edge stay 100% phase-locked!
                float organicRadiusMod = lerp(0.93, 1.07, FC26ValueNoise(rootPitchXZ * 0.40));
                float outerR = _RingOuterRadius * organicRadiusMod;
                float innerR = _RingInnerRadius * organicRadiusMod;

                float distXZ = length(rootPitchXZ - camPosLS.xz);
                float dist3D = distance(float3(rootPitchXZ.x, 0.0, rootPitchXZ.y), camPosLS);

                if (distXZ > outerR || distXZ < innerR)
                {
                    return false;
                }

                if (_EnableShaderFrustumCull > 0.5 && distXZ > 3.0)
                {
                    float3 camFwdLS = normalize(mul((float3x3)_FC26_PitchWorldToLocal, _RenderCameraFwdWS.xyz) + float3(1e-5, 0, 0));
                    float3 toBladeLS = normalize(float3(rootPitchXZ.x, 0.0, rootPitchXZ.y) - camPosLS);
                    if (dot(toBladeLS, camFwdLS) < _FrustumMinCos)
                    {
                        return false;
                    }
                }

                // =========================================================================
                // FULL-HEIGHT STOCHASTIC BLADE HANDOFF BETWEEN RINGS (ZERO BLURRY DIP!):
                // Between Ring 0 <-> Ring 1 (7.0m..9.2m) and Ring 1 <-> Ring 2 (17.8m..21.4m),
                // blades NEVER shrink down into stubby 1cm nubs! Instead, individual blades
                // hand off stochastically at 100% FULL HEIGHT so grass stays crisp everywhere!
                // =========================================================================
                float handoffSpan = 2.2 * organicRadiusMod;
                float innerKeep = (_RingInnerRadius > 0.01)
                    ? smoothstep(innerR, innerR + handoffSpan, distXZ)
                    : 1.0;

                float bladeKeepRand = frac(bladeHash * 0.83 + rnd.x * 0.41 + rnd.y * 0.29);
                float bladeScaleFactor = 1.0;

                if (_IsOuterMostRing > 0.5)
                {
                    // Outer-most ring (32m..43m): stochastic incoming handoff at inner edge, smooth horizon taper at far outer edge
                    float inBladeVis = saturate((innerKeep - bladeKeepRand * 0.78) / 0.22);
                    float horizonFade = 1.0 - smoothstep(outerR * 0.75, outerR, distXZ);
                    bladeScaleFactor = inBladeVis * horizonFade * altitudeFade;
                }
                else
                {
                    // Ring 0 & Ring 1: stochastic full-height handoff at BOTH inner and outer overlap!
                    float outerKeep = 1.0 - smoothstep(outerR - handoffSpan, outerR, distXZ);
                    float combinedKeep = min(innerKeep, outerKeep);
                    // Blades remain at 100% FULL HEIGHT until their individual stochastic threshold!
                    float bladeActive = saturate((combinedKeep - bladeKeepRand * 0.80) / 0.20);
                    bladeScaleFactor = bladeActive * altitudeFade;
                }

                if (bladeScaleFactor <= 0.005)
                {
                    return false;
                }

                float stripe01;
                float2 mowerDirLocal;
                FC26EvalMowingPattern(rootPitchXZ, _PitchWidth, _PitchLength, _StripeCount, _MowingPattern, stripe01, mowerDirLocal);
                float chalkMask = FC26EvalChalkLineMask(rootPitchXZ, _PitchWidth, _PitchLength, _LineWidth, 0.012) * _ChalkStrength;

                float2 fiberDirLocal = mowerDirLocal;
                float clumpSheenMask = 1.0;
                if (_UseTurfFlowMap > 0.5)
                {
                    float2 flowUV1 = rootPitchXZ * 0.55;
                    float2 flowUV2 = FC26RotateUV(rootPitchXZ * 0.105, 0.7986355, 0.6018150) + float2(0.41, 0.19);
                    half3 flow1 = FC26SampleStochasticLOD0(_TurfFlowGrainMap, sampler_TurfFlowGrainMap, flowUV1).rgb;
                    half3 flow2 = SAMPLE_TEXTURE2D_LOD(_TurfFlowGrainMap, sampler_TurfFlowGrainMap, flowUV2, 0).rgb;
                    FC26EvalFiberSwirlFlow(flow1, flow2, mowerDirLocal, _SwirlGrainWeight, fiberDirLocal, clumpSheenMask);
                }

                float macroSpotShorten = 0.0;
                if (_UsePitchMacroMap > 0.5)
                {
                    float2 fullSpan = float2(_PitchWidth + _ApronMargin * 2.0 + 8.0, _PitchLength + _ApronMargin * 2.0 + 8.0);
                    float2 macroUV01 = rootPitchXZ / max(fullSpan, float2(10.0, 10.0)) + 0.5;
                    half3 macroS = SAMPLE_TEXTURE2D_LOD(_PitchMacroMap, sampler_PitchMacroMap, saturate(macroUV01), 0).rgb;
                    macroSpotShorten = saturate((macroS.b - 0.25) * 1.2) * _EarthyPatchStrength;
                }

                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);

                // Sub-pixel anti-peppering gate:
                // Upright grass blades beyond ~13m (or when camera is > 10m high in Game View) are < 2px tall;
                // fading micro root/rib contrast to 1.0 before blades go sub-pixel completely prevents the dark speckled ring!
                float camHeightDetailGate = 1.0 - smoothstep(4.2, 10.5, camHeight);
                float closeDetailFade = (1.0 - smoothstep(5.0, 13.5, dist3D)) * camHeightDetailGate * altitudeFade;

                float perBladeRand = frac(rnd.x * 5.17 + bladeHash * 1.73);
                float clumpHeightScale = lerp(1.0, lerp(1.0 - _HeightVariance, 1.0 + _HeightVariance, perBladeRand) * bladeLocalHeightMult, 0.75);
                clumpHeightScale *= lerp(1.0, 0.65, macroSpotShorten);
                clumpHeightScale *= lerp(1.0, 0.76, chalkMask);

                // Keep height full while active, quick clean tuck only when bladeScaleFactor < 1
                float heightKeep = smoothstep(0.0, 0.45, bladeScaleFactor);
                float targetH = _BladeHeight * clumpHeightScale * heightKeep;
                float widthScale = (_BladeHeight / refH) * _BladeWidthScale * _RingCoverageWidthBoost
                                 * lerp(0.92, 1.12, perBladeRand) * lerp(1.0, 0.80, chalkMask) * saturate(bladeScaleFactor * 1.25);

                float3 scaledOS;
                scaledOS.x = input.positionOS.x * widthScale;
                scaledOS.z = input.positionOS.z * widthScale;
                scaledOS.y = height01 * targetH;

                float3 rotLS;
                rotLS.x = scaledOS.x * c - scaledOS.z * s;
                rotLS.z = scaledOS.x * s + scaledOS.z * c;
                rotLS.y = scaledOS.y;

                // Upright, perky stadium grass posture (~10-15 deg subtle natural splay, NOT overly bent!)
                float bendFactor = height01 * height01;
                float bladeLeanAngle = patchAngle + bladeHash * 6.2831853;
                float2 randomLeanDir = float2(cos(bladeLeanAngle), sin(bladeLeanAngle));
                float2 bendOffsetXZ = (fiberDirLocal * _MowingBend + randomLeanDir * _NaturalDroop) * (targetH * bendFactor);

                float2 windOffsetXZ = FC26EvalBladeWindOffset(
                    rootPitchXZ, perBladeRand, _WindSpeed, _WindStrength, _WindWaveScale, bendFactor, heightKeep);

                float3 rootLS = float3(rootPitchXZ.x, 0.0, rootPitchXZ.y);
                float3 rootWS = mul(_FC26_PitchLocalToWorld, float4(rootLS, 1.0)).xyz;

                float2 tramplePushWS;
                float trampleCompress, contactAO;
                FC26EvalTrampling(rootWS, tramplePushWS, trampleCompress, contactAO);

                float3 finalLS = rootLS + rotLS;
                finalLS.xz += bendOffsetXZ + windOffsetXZ;
                finalLS.y *= (1.0 - saturate(length(bendOffsetXZ) / max(targetH * 2.2, 1e-4)) * 0.10);
                finalLS.y *= (1.0 - trampleCompress * 0.78);

                float3 posWS = mul(_FC26_PitchLocalToWorld, float4(finalLS, 1.0)).xyz;
                posWS.xz += tramplePushWS * height01;

                float3 groundUpWS = normalize(mul((float3x3)_FC26_PitchLocalToWorld, float3(fiberDirLocal.x * 0.11, 1.0, fiberDirLocal.y * 0.11)));
                float3 mowerDirWS3 = mul((float3x3)_FC26_PitchLocalToWorld, float3(mowerDirLocal.x, 0.0, mowerDirLocal.y));
                float3 fiberDirWS3 = mul((float3x3)_FC26_PitchLocalToWorld, float3(fiberDirLocal.x, 0.0, fiberDirLocal.y));

                outPosWS = posWS;
                outRootLS = rootLS;
                outGroundUpWS = groundUpWS;
                outHeight01 = height01;
                outCloseDetailFade = closeDetailFade;
                outStripe01 = stripe01;
                outChalkMask = chalkMask;
                outClumpRand = perBladeRand;
                outContactAO = contactAO;
                outMowerDirWS = normalize(mowerDirWS3.xz + float2(1e-5, 1e-5));
                outFiberDirWS = normalize(fiberDirWS3.xz + float2(1e-5, 1e-5));
                outClumpSheenMask = clumpSheenMask;
                return true;
            }

            Varyings GrassVert(Attributes input)
            {
                Varyings o = (Varyings)0;

                float3 posWS, rootLS, groundUpWS;
                float height01, closeDetailFade, stripe01, chalkMask, clumpRand, contactAO, clumpSheenMask;
                float2 mowerDirWS, fiberDirWS;

                bool alive = ComputeGrassInstanceVertex(
                    input, posWS, rootLS, groundUpWS,
                    height01, closeDetailFade, stripe01, chalkMask, clumpRand, contactAO,
                    mowerDirWS, fiberDirWS, clumpSheenMask);

                if (!alive)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                o.positionWS = posWS;
                o.positionLS = rootLS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.groundUpWS = groundUpWS;
                o.uvAndClose = float4(input.uv, height01, closeDetailFade);
                o.turfData = float4(stripe01, chalkMask, clumpRand, contactAO);
                o.mowerAndFiber = float4(mowerDirWS.x, mowerDirWS.y, fiberDirWS.x, fiberDirWS.y);
                o.sheenAndFog = float2(clumpSheenMask, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 GrassFrag(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndClose.xy;
                float height01 = input.uvAndClose.z;
                float closeFade = input.uvAndClose.w;
                float stripe01 = input.turfData.x;
                float chalkMask = input.turfData.y;
                float clumpRand = input.turfData.z;
                float contactAO = input.turfData.w;
                float2 mowerDirWS = input.mowerAndFiber.xy;
                float2 fiberDirWS = input.mowerAndFiber.zw;
                float clumpSheenMask = input.sheenAndFog.x;
                float fogFactor = input.sheenAndFog.y;

                half4 customBladeTex = half4(1, 1, 1, 1);
                if (_UseBladeTexture > 0.5)
                {
                    customBladeTex = SAMPLE_TEXTURE2D(_BladeAlbedoAlphaMap, sampler_BladeAlbedoAlphaMap, uv);
                    clip(customBladeTex.a - _AlphaCutoff);
                }

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float mowerGrain = dot(-viewXZ, mowerDirWS);
                float anisoShift = mowerGrain * _AnisoSheen * 0.22 * (1.0 - abs(V.y) * 0.50);

                float2 pitchXZ = input.positionLS.xz;
                float bandBlend = saturate(stripe01 + anisoShift);
                half3 baseGreen = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));

                if (_UseBaseGrassMap > 0.5)
                {
                    float2 uvFine = pitchXZ * _GroundTiling;
                    half3 stochTex = FC26SampleStochasticGrad(_BaseGrassMap, sampler_BaseGrassMap, uvFine, ddx(uvFine), ddy(uvFine)).rgb;
                    baseGreen = FC26ApplyFineBladeTextureDetail(baseGreen, stochTex, 1.0);
                }

                float earthySpotMask = 0.0;
                float macroLushness = 0.5;
                if (_UsePitchMacroMap > 0.5)
                {
                    float2 fullSpan = float2(_PitchWidth + _ApronMargin * 2.0 + 8.0, _PitchLength + _ApronMargin * 2.0 + 8.0);
                    float2 macroUV01 = pitchXZ / max(fullSpan, float2(10.0, 10.0)) + 0.5;
                    float2 detailMacroUV = FC26RotateUV(pitchXZ * 0.037, 0.8746197, 0.4848096) + float2(0.23, 0.67);

                    half3 macroSample = SAMPLE_TEXTURE2D(_PitchMacroMap, sampler_PitchMacroMap, saturate(macroUV01)).rgb;
                    half3 detailMacro = SAMPLE_TEXTURE2D(_PitchMacroMap, sampler_PitchMacroMap, detailMacroUV).rgb;

                    FC26EvalMacroAndEarthyVariation(
                        pitchXZ, _PitchWidth, _PitchLength, _ApronMargin,
                        macroSample, detailMacro,
                        _MacroVariationStrength, _EarthyPatchStrength,
                        _DarkPatchColor.rgb, _LightPatchColor.rgb, _EarthySpotColor.rgb,
                        baseGreen, earthySpotMask, macroLushness);
                }

                baseGreen = FC26ApplyViewDependentFiberShift(baseGreen, V, fiberDirWS, clumpSheenMask, _ViewGrainShift, earthySpotMask);

                // Macro leaf V-fold 3D depth & micro-veins at close range (< 6m), fading to strictly
                // 1.000 luminance-neutral beyond 12.5m so wide/broadcast views have ZERO dark ring!
                float macroLeafFade = saturate((closeFade - 0.35) / 0.65);
                float depthAmt = clamp(_RootAOStrength, 0.0, 0.45) * closeFade;
                float neutralGrad = lerp(1.0 - depthAmt * 0.42, 1.0 + depthAmt * 0.42, height01);
                float macroRichGrad = lerp(0.74, 1.18, smoothstep(0.0, 0.92, height01));
                float bladeGrad = lerp(neutralGrad, macroRichGrad, macroLeafFade * 0.72);

                float zeroMeanRib = lerp(1.0, 0.93 + 0.14 * (1.0 - abs(uv.x - 0.5) * 2.0), closeFade);
                float microVeins = 1.0 + sin(uv.x * 31.4159) * (0.038 * macroLeafFade);
                float bladeVar = lerp(1.0, lerp(0.92, 1.08, clumpRand), closeFade);
                baseGreen *= (bladeGrad * zeroMeanRib * microVeins * bladeVar);

                // Subtle sunlit mowed-tip chlorophyll warmth in close-up
                float cutTipMask = smoothstep(0.76, 1.0, height01) * macroLeafFade * (1.0 - chalkMask);
                baseGreen = lerp(baseGreen, _DryTipTint.rgb * 1.02, cutTipMask * 0.22);

                if (_UseBladeTexture > 0.5)
                {
                    baseGreen *= customBladeTex.rgb * 1.25;
                }

                float chalkCoat = saturate(chalkMask * (1.0 - earthySpotMask * 0.22) * lerp(1.0, smoothstep(0.06, 0.30, height01), closeFade * 0.65));
                half3 albedo = lerp(baseGreen, _ChalkColor.rgb, chalkCoat);

                float3 N = normalize(input.groundUpWS);
                if (macroLeafFade > 0.005)
                {
                    // Subtle 3D V-fold curvature across blade width so close-up leaves catch realistic sun glints
                    float sideFold = (uv.x - 0.5) * 2.0 * (0.28 * macroLeafFade);
                    float leafAng = clumpRand * 6.2831853;
                    float2 leafSideXZ = float2(-sin(leafAng), cos(leafAng));
                    N = normalize(N + float3(leafSideXZ.x * sideFold, 0.0, leafSideXZ.y * sideFold));
                }
                if (_UseBladeNormalMap > 0.5 && closeFade > 0.01)
                {
                    float3 tsN = UnpackNormal(SAMPLE_TEXTURE2D(_BladeNormalMap, sampler_BladeNormalMap, uv));
                    N = normalize(N + float3(tsN.x, 0.0, tsN.y) * (0.25 * closeFade));
                }

                float roughness = lerp(1.0 - _SpecSmoothness, 0.85, max(earthySpotMask, chalkCoat));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half3 sh = max(SampleSH(N), half3(0.25, 0.30, 0.225));
                half3 ambient = albedo * sh * contactAO;

                float bladeSssMask = lerp(0.48, lerp(0.36, 0.60, height01), closeFade);
                half3 directLit = FC26ShadeTurfLightUnified(
                    mainLight, N, V, fiberDirWS, albedo, _DryTipTint.rgb,
                    roughness, _SubsurfaceScatter, bladeSssMask, earthySpotMask, chalkCoat);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += FC26ShadeTurfLightUnified(
                        addLight, N, V, fiberDirWS, albedo, _DryTipTint.rgb,
                        roughness, _SubsurfaceScatter, bladeSssMask, earthySpotMask, chalkCoat);
                }
                #endif

                half3 finalCol = ambient + directLit * contactAO;
                finalCol = MixFog(finalCol, fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        // =====================================================================
        // Soft Translucent Distance-Feathered Grass ShadowCaster Pass:
        // Uses Interleaved Gradient Noise (IGN) partial transmission + shadow-acne
        // push-off + smooth radial fade so turning ON Cast Grass Blade Shadows
        // gives delicate translucent micro-shadows WITHOUT dark circles!
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassShadowVert
            #pragma fragment GrassShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "FC26PitchCommon.hlsl"

            TEXTURE2D(_BladeAlbedoAlphaMap); SAMPLER(sampler_BladeAlbedoAlphaMap);

            float3 _LightDirection;
            float3 _LightPosition;

            CBUFFER_START(UnityPerMaterial)
                half4  _LushLightColor;
                half4  _LushDarkColor;
                half4  _DarkPatchColor;
                half4  _LightPatchColor;
                half4  _EarthySpotColor;
                half4  _DryTipTint;
                half4  _ChalkColor;
                float4 _RenderCameraPosWS;
                float4 _RenderCameraFwdWS;

                float  _UseBladeTexture;
                float  _AlphaCutoff;
                float  _UseBladeNormalMap;
                float  _UseBaseGrassMap;
                float  _UsePitchMacroMap;
                float  _UseTurfFlowMap;
                float  _GroundTiling;

                float  _MacroVariationStrength;
                float  _EarthyPatchStrength;

                float  _BladeHeight;
                float  _BladeWidthScale;
                float  _HeightVariance;
                float  _MowingBend;
                float  _NaturalDroop;
                float  _MeshReferenceHeight;
                float  _MeshMinY;
                float  _IsProceduralPatch;

                float  _RootAOStrength;
                float  _BladeShadowOpacity;
                float  _SpecSmoothness;
                float  _AnisoSheen;
                float  _SwirlGrainWeight;
                float  _ViewGrainShift;
                float  _SubsurfaceScatter;

                float  _WindSpeed;
                float  _WindStrength;
                float  _WindWaveScale;

                float  _PitchWidth;
                float  _PitchLength;
                float  _ApronMargin;
                float  _LineWidth;
                float  _ChalkStrength;
                int    _MowingPattern;
                float  _StripeCount;
                float  _StripeContrast;

                int    _RingGridSide;
                float  _RingCellSpacing;
                float  _RingInnerRadius;
                float  _RingOuterRadius;
                float  _RingCoverageWidthBoost;
                float  _IsOuterMostRing;
                float  _EnableShaderFrustumCull;
                float  _FrustumMinCos;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                half4  color      : COLOR;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS    : SV_POSITION;
                float3 uvAndShadowOp : TEXCOORD0; // xy = uv, z = effectiveShadowOpacity
            };

            Varyings GrassShadowVert(Attributes input)
            {
                Varyings o = (Varyings)0;

                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;
                float altitudeFade = 1.0 - smoothstep(4.2, 9.5, abs(camPosLS.y));
                if (altitudeFade <= 0.005)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                uint gridN = max((uint)_RingGridSide, 2u);
                float spacing = max(_RingCellSpacing, 0.015);
                float2 anchorCell = floor(camPosLS.xz / spacing);

                int halfN = (int)(gridN >> 1);
                int ix = (int)(input.instanceID % gridN) - halfN;
                int iz = (int)(input.instanceID / gridN) - halfN;
                float2 cellIndex = anchorCell + float2(ix, iz);

                float3 rnd = FC26Hash32(cellIndex);
                float jitterScale = (_IsProceduralPatch > 0.5) ? 0.38 : 0.92;
                float2 cellCenterXZ = (cellIndex + (rnd.xy - 0.5) * jitterScale) * spacing;

                float angle = rnd.z * 6.2831853;
                float s, c;
                sincos(angle, s, c);

                float2 scatterXZ = float2(0.0, 0.0);
                float bladeHash = input.color.r;
                float bladeLocalHeightMult = 1.0;
                if (_IsProceduralPatch > 0.5)
                {
                    scatterXZ = float2(
                        input.uv1.x * c - input.uv1.y * s,
                        input.uv1.x * s + input.uv1.y * c) * spacing;
                    bladeHash = input.uv1.z;
                    bladeLocalHeightMult = max(0.75, input.uv1.w);
                }

                float2 rootPitchXZ = cellCenterXZ + scatterXZ;
                float distXZ = length(rootPitchXZ - camPosLS.xz);
                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin - 0.06;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin - 0.06;

                if (abs(rootPitchXZ.x) > halfTotalW || abs(rootPitchXZ.y) > halfTotalL ||
                    distXZ > _RingOuterRadius * 0.85 || distXZ < _RingInnerRadius)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                // Feather shadow opacity smoothly to 0 well before Ring 0 ends -> ZERO dark shadow circle!
                // Blade-locked stochastic shadow width keeps soft micro-shadows 100% temporally rock-solid in video!
                float radialShadowFade = 1.0 - smoothstep(_RingOuterRadius * 0.22, _RingOuterRadius * 0.78, distXZ);
                float shadowOp = _BladeShadowOpacity * radialShadowFade * altitudeFade;
                float bladeShadowHash = frac(bladeHash * 0.7548776 + rnd.x * 0.5698403 + rnd.y * 0.324718);
                float bladeShadowKeep = saturate((shadowOp * 1.55 - bladeShadowHash * 0.65) / 0.30);
                if (bladeShadowKeep <= 0.015)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);
                float perBladeRand = frac(rnd.x * 5.17 + bladeHash * 1.73);
                float clumpHeightScale = lerp(1.0, lerp(1.0 - _HeightVariance, 1.0 + _HeightVariance, perBladeRand) * bladeLocalHeightMult, 0.75);

                float targetH = _BladeHeight * clumpHeightScale;
                float slenderShadowWidth = (_BladeHeight / refH) * _BladeWidthScale * 0.72 * bladeShadowKeep;

                float3 rotLS;
                rotLS.x = (input.positionOS.x * c - input.positionOS.z * s) * slenderShadowWidth;
                rotLS.z = (input.positionOS.x * s + input.positionOS.z * c) * slenderShadowWidth;
                rotLS.y = height01 * targetH;

                float bendFactor = height01 * height01;
                float bladeLeanAngle = angle + bladeHash * 6.2831853;
                float2 randomLeanDir = float2(cos(bladeLeanAngle), sin(bladeLeanAngle));
                float2 windOffsetXZ = FC26EvalBladeWindOffset(
                    rootPitchXZ, perBladeRand, _WindSpeed, _WindStrength, _WindWaveScale, bendFactor, 1.0);

                float3 rootLS = float3(rootPitchXZ.x, 0.0, rootPitchXZ.y);
                float3 rootWS = mul(_FC26_PitchLocalToWorld, float4(rootLS, 1.0)).xyz;
                float2 tramplePushWS;
                float trampleCompress, contactAO;
                FC26EvalTrampling(rootWS, tramplePushWS, trampleCompress, contactAO);

                float3 finalLS = rootLS + rotLS;
                finalLS.xz += randomLeanDir * (_NaturalDroop * targetH * bendFactor) + windOffsetXZ;
                finalLS.y *= (1.0 - trampleCompress * 0.78);

                float3 posWS = mul(_FC26_PitchLocalToWorld, float4(finalLS, 1.0)).xyz;
                posWS.xz += tramplePushWS * height01;
                float3 normWS = float3(0, 1, 0);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
                #else
                float3 lightDir = _LightDirection;
                #endif

                // Subtle 6mm anti-self-acne push along light ray so grass blades cast crisp, airy micro-shadows onto neighboring blades!
                posWS -= lightDir * 0.006;

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                o.positionCS = posCS;
                o.uvAndShadowOp = float3(input.uv, shadowOp);
                return o;
            }

            half4 GrassShadowFrag(Varyings input) : SV_Target
            {
                if (_UseBladeTexture > 0.5)
                {
                    half alpha = SAMPLE_TEXTURE2D(_BladeAlbedoAlphaMap, sampler_BladeAlbedoAlphaMap, input.uvAndShadowOp.xy).a;
                    clip(alpha - _AlphaCutoff);
                }

                return 0;
            }
            ENDHLSL
        }
    }
}
