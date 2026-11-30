Shader "FC26PitchTurfPro/FC26GrassBlades"
{
    Properties
    {
        [Header(Custom Blade Texture Slots Optional)]
        _BladeAlbedoAlphaMap ("Custom Blade Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [Toggle] _UseBladeTexture ("Use Custom Blade Texture", Float) = 0
        _AlphaCutoff ("Custom Texture Alpha Cutoff", Range(0.05, 0.9)) = 0.35
        [Normal] _BladeNormalMap ("Custom Blade Normal Map (Optional)", 2D) = "bump" {}
        [Toggle] _UseBladeNormalMap ("Use Custom Blade Normal Map", Float) = 0
        _BaseGrassMap ("Ground Turf Albedo (Synced)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Ground Albedo Sync", Float) = 1
        _GroundTiling ("Ground Tiling", Float) = 0.74

        [Header(FC26 Grass Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.215, 0.495, 0.142, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.162, 0.410, 0.108, 1)
        _RootSoilColor ("Worn Loam Accent Color", Color) = (0.145, 0.185, 0.088, 1)
        _DryTipTint ("Chlorophyll Tip & SSS Tint", Color) = (0.34, 0.58, 0.18, 1)
        _ChalkColor ("Chalk Paint Color", Color) = (0.95, 0.97, 0.96, 1)
        _ChalkStrength ("Chalk Paint Strength", Range(0.0, 1.0)) = 0.94

        [Header(Grass Blade Dimensions and Bending)]
        _BladeHeight ("Stadium Mowed Grass Height (meters)", Range(0.015, 0.12)) = 0.039
        _BladeWidthScale ("Blade Width Multiplier", Range(0.3, 3.5)) = 1.25
        _HeightVariance ("Clump Height Randomness", Range(0.0, 0.6)) = 0.22
        _MowingBend ("Mower Roll Physical Lean", Range(0.0, 0.8)) = 0.36
        _NaturalDroop ("Blade Natural Curve", Range(0.0, 0.8)) = 0.28
        _MeshReferenceHeight ("Source Mesh Height Normalization", Float) = 1.0
        _MeshMinY ("Source Mesh Min Y", Float) = 0.0
        _IsProceduralPatch ("Is Procedural Micro-Sod Patch", Float) = 1.0

        [Header(Shading Shadows and SSS)]
        _RootAOStrength ("Close-Up Root Depth Contrast", Range(0.0, 0.5)) = 0.22
        _BladeNormalBlend ("Close-Up 3D Blade Normal Blend", Range(0.0, 1.0)) = 0.34
        _SpecSmoothness ("Blade Specular Smoothness", Range(0.05, 0.85)) = 0.34
        _AnisoSheen ("Anisotropic Mower Sheen", Range(0.0, 1.0)) = 0.40
        _SubsurfaceScatter ("Sun Backlit Chlorophyll SSS", Range(0.0, 1.5)) = 0.58

        [Header(Wind Breeze)]
        _WindSpeed ("Stadium Breeze Speed", Range(0.0, 6.0)) = 1.55
        _WindStrength ("Stadium Breeze Amplitude", Range(0.0, 0.05)) = 0.007
        _WindWaveScale ("Wind Gust Frequency", Float) = 0.45

        [Header(Pitch Sync and Ring Instancing)]
        _PitchWidth ("FIFA Pitch Width", Float) = 68.0
        _PitchLength ("FIFA Pitch Length", Float) = 105.0
        _ApronMargin ("Turf Apron Margin", Float) = 7.0
        _LineWidth ("Chalk Line Width", Float) = 0.12
        _MowingPattern ("Mowing Pattern", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Contrast", Float) = 0.15
        _WearIntensity ("Match Wear Intensity", Float) = 0.20

        _RingGridSide ("Ring Grid Side Count", Int) = 272
        _RingCellSpacing ("Ring Cell Spacing", Float) = 0.052
        _RingInnerRadius ("Ring Inner Radius", Float) = 0.0
        _RingOuterRadius ("Ring Outer Radius", Float) = 7.0
        _RingCoverageWidthBoost ("Ring Coverage Width Boost", Float) = 1.0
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

            CBUFFER_START(UnityPerMaterial)
                half4  _LushLightColor;
                half4  _LushDarkColor;
                half4  _RootSoilColor;
                half4  _DryTipTint;
                half4  _ChalkColor;
                float4 _RenderCameraPosWS;
                float4 _RenderCameraFwdWS;

                float  _UseBladeTexture;
                float  _AlphaCutoff;
                float  _UseBladeNormalMap;
                float  _UseBaseGrassMap;
                float  _GroundTiling;

                float  _BladeHeight;
                float  _BladeWidthScale;
                float  _HeightVariance;
                float  _MowingBend;
                float  _NaturalDroop;
                float  _MeshReferenceHeight;
                float  _MeshMinY;
                float  _IsProceduralPatch;

                float  _RootAOStrength;
                float  _BladeNormalBlend;
                float  _SpecSmoothness;
                float  _AnisoSheen;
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
                float  _WearIntensity;

                int    _RingGridSide;
                float  _RingCellSpacing;
                float  _RingInnerRadius;
                float  _RingOuterRadius;
                float  _RingCoverageWidthBoost;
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
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 positionLS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float3 groundUpWS   : TEXCOORD3;
                float4 uvAndClose   : TEXCOORD4; // xy = uv, z = height01, w = closeDetailFade
                float4 turfData     : TEXCOORD5; // x = stripe01, y = chalkMask, z = clumpRand, w = contactAO
                float4 mowerWearFog : TEXCOORD6; // xy = mowerDirWS, z = wear, w = fogFactor
            };

            bool ComputeGrassInstanceVertex(
                Attributes input,
                out float3 outPosWS,
                out float3 outRootLS,
                out float3 outNormalWS,
                out float3 outGroundUpWS,
                out float  outHeight01,
                out float  outCloseDetailFade,
                out float  outStripe01,
                out float  outChalkMask,
                out float  outClumpRand,
                out float  outContactAO,
                out float2 outMowerDirWS,
                out float  outWear)
            {
                outPosWS = 0;
                outRootLS = 0;
                outNormalWS = float3(0, 1, 0);
                outGroundUpWS = float3(0, 1, 0);
                outHeight01 = 0;
                outCloseDetailFade = 0;
                outStripe01 = 0.5;
                outChalkMask = 0;
                outClumpRand = 0.5;
                outContactAO = 1.0;
                outMowerDirWS = float2(0, 1);
                outWear = 0;

                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;

                // Camera Altitude Smooth Fade: when camera pulls high (>7m..18m), 3D grass tucks smoothly
                // into the color-matched mipmapped ground texture so high broadcast views have ZERO bullseye rings!
                float camHeight = abs(camPosLS.y);
                float altitudeFade = 1.0 - smoothstep(7.0, 18.0, camHeight);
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

                // Organic noisy radius perturbation breaks up circular ring silhouettes completely!
                float organicRadiusMod = lerp(0.88, 1.12, FC26ValueNoise(cellCenterXZ * 0.42));
                float outerR = _RingOuterRadius * organicRadiusMod;
                float innerR = _RingInnerRadius * organicRadiusMod;

                float distXZ = length(cellCenterXZ - camPosLS.xz);
                float dist3D = distance(float3(cellCenterXZ.x, 0.0, cellCenterXZ.y), camPosLS);
                if (distXZ > outerR || distXZ < innerR)
                {
                    return false;
                }

                // Fast GPU camera cone frustum culling
                if (_EnableShaderFrustumCull > 0.5 && distXZ > 2.6)
                {
                    float3 camFwdLS = normalize(mul((float3x3)_FC26_PitchWorldToLocal, _RenderCameraFwdWS.xyz) + float3(1e-5, 0, 0));
                    float3 toCellLS = normalize(float3(cellCenterXZ.x, 0.0, cellCenterXZ.y) - camPosLS);
                    if (dot(toCellLS, camFwdLS) < _FrustumMinCos)
                    {
                        return false;
                    }
                }

                // Wide, gentle feathered crossfade across rings (35% overlap span!) + camera altitude fade
                float outerFade = 1.0 - smoothstep(outerR * 0.65, outerR, distXZ);
                float innerFadeSpan = max(2.2, (outerR - innerR) * 0.30);
                float innerFade = (_RingInnerRadius > 0.01)
                    ? smoothstep(innerR, innerR + innerFadeSpan, distXZ)
                    : 1.0;
                float ringEnvelope = outerFade * innerFade * altitudeFade;
                if (ringEnvelope <= 0.003)
                {
                    return false;
                }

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
                    bladeLocalHeightMult = max(0.6, input.uv1.w);
                }

                float2 rootPitchXZ = cellCenterXZ + bladeScatterOffsetXZ;

                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin - 0.06;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin - 0.06;
                if (abs(rootPitchXZ.x) > halfTotalW || abs(rootPitchXZ.y) > halfTotalL)
                {
                    return false;
                }

                float stripe01;
                float2 mowerDirLocal;
                FC26EvalMowingPattern(rootPitchXZ, _PitchWidth, _PitchLength, _StripeCount, _MowingPattern, stripe01, mowerDirLocal);
                float wear = FC26EvalTurfWear(rootPitchXZ, _PitchWidth, _PitchLength, _WearIntensity);
                float chalkMask = FC26EvalChalkLineMask(rootPitchXZ, _PitchWidth, _PitchLength, _LineWidth, 0.012) * _ChalkStrength;

                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);

                // Close-up micro-contrast weight: crisp individual blades within 0~4m, smoothly converging
                // 100% to anti-aliased ground shading by 10.5m -> ZERO distance sparkle & ZERO ring seam!
                float closeDetailFade = (1.0 - smoothstep(3.2, 10.5, dist3D)) * altitudeFade * ringEnvelope;

                float perBladeRand = frac(rnd.x * 5.17 + bladeHash * 1.73);
                float clumpHeightScale = lerp(1.0, lerp(1.0 - _HeightVariance, 1.0 + _HeightVariance, perBladeRand) * bladeLocalHeightMult, 0.65);
                clumpHeightScale *= lerp(1.0, 0.66, wear);
                // Keep white chalk-line grass neatly trimmed so line edges stay razor-crisp!
                clumpHeightScale *= lerp(1.0, 0.72, chalkMask);

                float targetH = _BladeHeight * clumpHeightScale * ringEnvelope;
                float widthScale = (_BladeHeight / refH) * _BladeWidthScale * _RingCoverageWidthBoost
                                 * lerp(0.92, 1.10, perBladeRand) * lerp(1.0, 0.78, chalkMask) * saturate(ringEnvelope * 1.40);

                float3 scaledOS;
                scaledOS.x = input.positionOS.x * widthScale;
                scaledOS.z = input.positionOS.z * widthScale;
                scaledOS.y = height01 * targetH;

                float3 rotLS;
                rotLS.x = scaledOS.x * c - scaledOS.z * s;
                rotLS.z = scaledOS.x * s + scaledOS.z * c;
                rotLS.y = scaledOS.y;

                float3 rotNormLS;
                rotNormLS.x = input.normalOS.x * c - input.normalOS.z * s;
                rotNormLS.z = input.normalOS.x * s + input.normalOS.z * c;
                rotNormLS.y = input.normalOS.y;

                float bendFactor = height01 * height01;
                float bladeLeanAngle = patchAngle + bladeHash * 6.2831853;
                float2 randomLeanDir = float2(cos(bladeLeanAngle), sin(bladeLeanAngle));
                float2 bendOffsetXZ = (mowerDirLocal * _MowingBend + randomLeanDir * _NaturalDroop) * (targetH * bendFactor);

                float windPhase = _Time.y * _WindSpeed + dot(rootPitchXZ, float2(0.85, 0.52)) * _WindWaveScale + perBladeRand * 2.4;
                float windGust = sin(windPhase) * 0.65 + cos(windPhase * 1.73 + 1.2) * 0.35;
                float2 windOffsetXZ = float2(0.8, 0.6) * (windGust * _WindStrength * bendFactor * ringEnvelope);

                float3 rootLS = float3(rootPitchXZ.x, 0.0, rootPitchXZ.y);
                float3 rootWS = mul(_FC26_PitchLocalToWorld, float4(rootLS, 1.0)).xyz;

                float2 tramplePushWS;
                float trampleCompress, contactAO;
                FC26EvalTrampling(rootWS, tramplePushWS, trampleCompress, contactAO);

                float3 finalLS = rootLS + rotLS;
                finalLS.xz += bendOffsetXZ + windOffsetXZ;
                finalLS.y *= (1.0 - saturate(length(bendOffsetXZ) / max(targetH * 1.8, 1e-4)) * 0.18);
                finalLS.y *= (1.0 - trampleCompress * 0.80);

                float3 posWS = mul(_FC26_PitchLocalToWorld, float4(finalLS, 1.0)).xyz;
                posWS.xz += tramplePushWS * height01;

                // Match exact ground normal tilt (0.085) so distant blades shade identically to ground!
                float3 groundUpWS = normalize(mul((float3x3)_FC26_PitchLocalToWorld, float3(mowerDirLocal.x * 0.085, 1.0, mowerDirLocal.y * 0.085)));
                float3 bladeNormWS = normalize(mul((float3x3)_FC26_PitchLocalToWorld, rotNormLS));
                float3 mowerDirWS3 = mul((float3x3)_FC26_PitchLocalToWorld, float3(mowerDirLocal.x, 0.0, mowerDirLocal.y));

                outPosWS = posWS;
                outRootLS = rootLS;
                outNormalWS = bladeNormWS;
                outGroundUpWS = groundUpWS;
                outHeight01 = height01;
                outCloseDetailFade = closeDetailFade;
                outStripe01 = stripe01;
                outChalkMask = chalkMask * (1.0 - wear * 0.25);
                outClumpRand = perBladeRand;
                outContactAO = contactAO;
                outMowerDirWS = normalize(mowerDirWS3.xz + float2(1e-5, 1e-5));
                outWear = wear;
                return true;
            }

            Varyings GrassVert(Attributes input)
            {
                Varyings o = (Varyings)0;

                float3 posWS, rootLS, bladeNormWS, groundUpWS;
                float height01, closeDetailFade, stripe01, chalkMask, clumpRand, contactAO, wear;
                float2 mowerDirWS;

                bool alive = ComputeGrassInstanceVertex(
                    input, posWS, rootLS, bladeNormWS, groundUpWS,
                    height01, closeDetailFade, stripe01, chalkMask, clumpRand, contactAO, mowerDirWS, wear);

                if (!alive)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                o.positionWS = posWS;
                o.positionLS = rootLS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = bladeNormWS;
                o.groundUpWS = groundUpWS;
                o.uvAndClose = float4(input.uv, height01, closeDetailFade);
                o.turfData = float4(stripe01, chalkMask, clumpRand, contactAO);
                o.mowerWearFog = float4(mowerDirWS.x, mowerDirWS.y, wear, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 GrassFrag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float2 uv = input.uvAndClose.xy;
                float height01 = input.uvAndClose.z;
                float closeFade = input.uvAndClose.w;
                float stripe01 = input.turfData.x;
                float chalkMask = input.turfData.y;
                float clumpRand = input.turfData.z;
                float contactAO = input.turfData.w;
                float2 mowerDirWS = input.mowerWearFog.xy;
                float wear = input.mowerWearFog.z;
                float fogFactor = input.mowerWearFog.w;

                half4 customBladeTex = half4(1, 1, 1, 1);
                if (_UseBladeTexture > 0.5)
                {
                    customBladeTex = SAMPLE_TEXTURE2D(_BladeAlbedoAlphaMap, sampler_BladeAlbedoAlphaMap, uv);
                    clip(customBladeTex.a - _AlphaCutoff);
                }

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float viewGrain = dot(-viewXZ, mowerDirWS);
                float anisoShift = viewGrain * _AnisoSheen * 0.20 * (1.0 - abs(V.y) * 0.55);

                // 1. Exact same base palette + macro patch + dual-scale mipmapped texture as FC26PitchSurface!
                float2 pitchXZ = input.positionLS.xz;
                float macroPatch = FC26Fbm2(pitchXZ * 0.22);
                float bandBlend = saturate(stripe01 + anisoShift);
                half3 baseGreen = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));
                baseGreen *= lerp(0.96, 1.04, macroPatch);

                if (_UseBaseGrassMap > 0.5)
                {
                    float2 uvFine = pitchXZ * _GroundTiling;
                    float2 uvMacro = FC26RotateUV34(pitchXZ * (_GroundTiling * 0.29)) + float2(0.37, 0.71);
                    half3 fineTex = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, uvFine).rgb;
                    half3 macroTex = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, uvMacro).rgb;
                    baseGreen = FC26ApplyGroundTextureDetail(baseGreen, fineTex, macroTex, 1.0);
                }

                baseGreen = lerp(baseGreen, _RootSoilColor.rgb, wear * 0.35);

                // 2. Occlusion-Compensated & Zero-Bias Close-Up 3D Blade Nuance:
                //    Upper canopy (height01 >= 0.72) is anchored strictly at 1.00x, while root crevices (0..0.5)
                //    have gentle 0.84x depth + zero-mean cylindrical rib roundness across uv.x!
                float depthAmt = clamp(_RootAOStrength, 0.0, 0.35) * closeFade;
                float occCompensatedGrad = lerp(1.0 - depthAmt * 0.75, 1.00, smoothstep(0.0, 0.72, height01));
                float zeroMeanRib = lerp(1.0, 0.94 + 0.12 * (1.0 - abs(uv.x - 0.5) * 2.0), closeFade);
                float bladeVar = lerp(1.0, lerp(0.95, 1.05, clumpRand), closeFade);
                baseGreen *= (occCompensatedGrad * zeroMeanRib * bladeVar);

                if (_UseBladeTexture > 0.5)
                {
                    baseGreen *= customBladeTex.rgb * 1.25;
                }

                // 3. Chalk paint coating on white lines
                float chalkCoat = saturate(chalkMask * lerp(1.0, smoothstep(0.06, 0.30, height01), closeFade * 0.65));
                half3 albedo = lerp(baseGreen, _ChalkColor.rgb, chalkCoat);

                // 4. Use macro groundUpWS for diffuse irradiance (eliminating Cull-Off view-flip brightness bias
                //    that caused foreground rings!), with subtle zero-mean lateral normal nuance up close only.
                float3 N = normalize(input.groundUpWS);
                if (_UseBladeNormalMap > 0.5 && closeFade > 0.01)
                {
                    float3 tsN = UnpackNormal(SAMPLE_TEXTURE2D(_BladeNormalMap, sampler_BladeNormalMap, uv));
                    N = normalize(N + float3(tsN.x, 0.0, tsN.y) * (0.25 * closeFade));
                }

                float roughness = lerp(1.0 - _SpecSmoothness, 0.82, max(wear, chalkCoat));

                // 5. Shared Unified FC26 Lighting (100.0% matched to FC26PitchSurface at every sun/view angle!)
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                float ambientAO = lerp(1.0, lerp(0.88, 1.00, smoothstep(0.0, 0.72, height01)), closeFade) * contactAO;
                half3 sh = max(SampleSH(N), half3(0.24, 0.29, 0.22));
                half3 ambient = albedo * sh * ambientAO;

                float bladeSssMask = lerp(0.48, lerp(0.24, 0.48, smoothstep(0.05, 0.75, height01)), closeFade);
                half3 directLit = FC26ShadeTurfLightUnified(
                    mainLight, N, V, mowerDirWS, albedo, _DryTipTint.rgb,
                    roughness, _SubsurfaceScatter, bladeSssMask, wear, chalkCoat);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += FC26ShadeTurfLightUnified(
                        addLight, N, V, mowerDirWS, albedo, _DryTipTint.rgb,
                        roughness, _SubsurfaceScatter, bladeSssMask, wear, chalkCoat);
                }
                #endif

                half3 finalCol = ambient + directLit * contactAO;
                finalCol = MixFog(finalCol, fogFactor);
                return half4(finalCol, 1.0);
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
                half4  _RootSoilColor;
                half4  _DryTipTint;
                half4  _ChalkColor;
                float4 _RenderCameraPosWS;
                float4 _RenderCameraFwdWS;

                float  _UseBladeTexture;
                float  _AlphaCutoff;
                float  _UseBladeNormalMap;
                float  _UseBaseGrassMap;
                float  _GroundTiling;

                float  _BladeHeight;
                float  _BladeWidthScale;
                float  _HeightVariance;
                float  _MowingBend;
                float  _NaturalDroop;
                float  _MeshReferenceHeight;
                float  _MeshMinY;
                float  _IsProceduralPatch;

                float  _RootAOStrength;
                float  _BladeNormalBlend;
                float  _SpecSmoothness;
                float  _AnisoSheen;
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
                float  _WearIntensity;

                int    _RingGridSide;
                float  _RingCellSpacing;
                float  _RingInnerRadius;
                float  _RingOuterRadius;
                float  _RingCoverageWidthBoost;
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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings GrassShadowVert(Attributes input)
            {
                Varyings o = (Varyings)0;

                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;
                float altitudeFade = 1.0 - smoothstep(7.0, 18.0, abs(camPosLS.y));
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

                float distXZ = length(cellCenterXZ - camPosLS.xz);
                if (distXZ > _RingOuterRadius || distXZ < _RingInnerRadius)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                float angle = rnd.z * 6.2831853;
                float s, c;
                sincos(angle, s, c);

                float2 scatterXZ = float2(0.0, 0.0);
                if (_IsProceduralPatch > 0.5)
                {
                    scatterXZ = float2(
                        input.uv1.x * c - input.uv1.y * s,
                        input.uv1.x * s + input.uv1.y * c) * spacing;
                }

                float2 rootPitchXZ = cellCenterXZ + scatterXZ;
                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin - 0.06;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin - 0.06;
                if (abs(rootPitchXZ.x) > halfTotalW || abs(rootPitchXZ.y) > halfTotalL)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                float outerFade = 1.0 - smoothstep(_RingOuterRadius * 0.65, _RingOuterRadius, distXZ);
                float innerFadeSpan = max(2.2, (_RingOuterRadius - _RingInnerRadius) * 0.30);
                float innerFade = (_RingInnerRadius > 0.01) ? smoothstep(_RingInnerRadius, _RingInnerRadius + innerFadeSpan, distXZ) : 1.0;
                float ringEnvelope = outerFade * innerFade * altitudeFade;

                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);
                float targetH = _BladeHeight * ringEnvelope;
                float widthScale = (_BladeHeight / refH) * _BladeWidthScale * _RingCoverageWidthBoost * saturate(ringEnvelope * 1.40);

                float3 rotLS;
                rotLS.x = (input.positionOS.x * c - input.positionOS.z * s) * widthScale;
                rotLS.z = (input.positionOS.x * s + input.positionOS.z * c) * widthScale;
                rotLS.y = height01 * targetH;

                float3 finalLS = float3(rootPitchXZ.x, 0.0, rootPitchXZ.y) + rotLS;
                float3 posWS = mul(_FC26_PitchLocalToWorld, float4(finalLS, 1.0)).xyz;
                float3 normWS = float3(0, 1, 0);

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

                o.positionCS = posCS;
                o.uv = input.uv;
                return o;
            }

            half4 GrassShadowFrag(Varyings input) : SV_Target
            {
                if (_UseBladeTexture > 0.5)
                {
                    half alpha = SAMPLE_TEXTURE2D(_BladeAlbedoAlphaMap, sampler_BladeAlbedoAlphaMap, input.uv).a;
                    clip(alpha - _AlphaCutoff);
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
