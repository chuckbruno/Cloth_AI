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
        _BaseGrassMap ("Custom Ground Tint Map (Optional)", 2D) = "white" {}
        [Toggle] _UseBaseGrassMap ("Use Custom Ground Tint Map", Float) = 0
        _GroundTiling ("Ground Tint Tiling", Float) = 1.25

        [Header(FC26 Grass Palette)]
        _LushLightColor ("Mower Light Band Green", Color) = (0.165, 0.405, 0.125, 1)
        _LushDarkColor ("Mower Dark Band Green", Color) = (0.118, 0.325, 0.095, 1)
        _RootSoilColor ("Root Shadow Tint", Color) = (0.055, 0.115, 0.042, 1)
        _DryTipTint ("Chlorophyll Tip & SSS Tint", Color) = (0.32, 0.54, 0.17, 1)
        _ChalkColor ("Chalk Paint Color", Color) = (0.95, 0.97, 0.96, 1)
        _ChalkStrength ("Chalk Paint Strength", Range(0.0, 1.0)) = 0.95

        [Header(Grass Blade Dimensions and Bending)]
        _BladeHeight ("Stadium Mowed Grass Height (meters)", Range(0.015, 0.12)) = 0.038
        _BladeWidthScale ("Blade Width Multiplier", Range(0.3, 3.5)) = 1.15
        _HeightVariance ("Clump Height Randomness", Range(0.0, 0.6)) = 0.26
        _MowingBend ("Mower Roll Physical Lean", Range(0.0, 0.8)) = 0.36
        _NaturalDroop ("Blade Natural Curve", Range(0.0, 0.8)) = 0.28
        _MeshReferenceHeight ("Source Mesh Height Normalization", Float) = 1.0
        _MeshMinY ("Source Mesh Min Y", Float) = 0.0
        _IsProceduralPatch ("Is Procedural Micro-Sod Patch", Float) = 1.0

        [Header(Shading Shadows and SSS)]
        _RootAOStrength ("Root Self-Shadow AO", Range(0.0, 0.95)) = 0.68
        _BladeNormalBlend ("3D Blade vs Surface Normal Blend", Range(0.0, 1.0)) = 0.44
        _SpecSmoothness ("Blade Specular Smoothness", Range(0.05, 0.85)) = 0.38
        _AnisoSheen ("Anisotropic Mower Sheen", Range(0.0, 1.0)) = 0.44
        _SubsurfaceScatter ("Sun Backlit Chlorophyll SSS", Range(0.0, 1.5)) = 0.68

        [Header(Wind Breeze)]
        _WindSpeed ("Stadium Breeze Speed", Range(0.0, 6.0)) = 1.65
        _WindStrength ("Stadium Breeze Amplitude", Range(0.0, 0.05)) = 0.008
        _WindWaveScale ("Wind Gust Frequency", Float) = 0.45

        [Header(Pitch Sync and Ring Instancing)]
        _PitchWidth ("FIFA Pitch Width", Float) = 68.0
        _PitchLength ("FIFA Pitch Length", Float) = 105.0
        _ApronMargin ("Turf Apron Margin", Float) = 7.0
        _LineWidth ("Chalk Line Width", Float) = 0.12
        _MowingPattern ("Mowing Pattern", Int) = 0
        _StripeCount ("Mowing Stripe Count", Float) = 18.0
        _StripeContrast ("Mowing Stripe Contrast", Float) = 0.16
        _WearIntensity ("Match Wear Intensity", Float) = 0.26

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

            // Full URP Main Cascaded + Soft + Screen + Additional Floodlight Shadows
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
                float4 uv1        : TEXCOORD1; // xy = cell scatter [-0.54..+0.54], z = bladeHash, w = bladeHeightScale
                half4  color      : COLOR;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 groundUpWS  : TEXCOORD2;
                float4 uvAndHeight : TEXCOORD3; // xy = uv, z = height01, w = dist01
                float4 turfData    : TEXCOORD4; // x = stripe01, y = chalkMask, z = clumpRand, w = contactAO
                float3 mowerAndWear: TEXCOORD5; // xy = mowerDirWS, z = wear
                float  fogFactor   : TEXCOORD6;
            };

            bool ComputeGrassInstanceVertex(
                Attributes input,
                out float3 outPosWS,
                out float3 outNormalWS,
                out float3 outGroundUpWS,
                out float  outHeight01,
                out float  outDist01,
                out float  outStripe01,
                out float  outChalkMask,
                out float  outClumpRand,
                out float  outContactAO,
                out float2 outMowerDirWS,
                out float  outWear)
            {
                outPosWS = 0;
                outNormalWS = float3(0, 1, 0);
                outGroundUpWS = float3(0, 1, 0);
                outHeight01 = 0;
                outDist01 = 0;
                outStripe01 = 0.5;
                outChalkMask = 0;
                outClumpRand = 0.5;
                outContactAO = 1.0;
                outMowerDirWS = float2(0, 1);
                outWear = 0;

                uint gridN = max((uint)_RingGridSide, 2u);
                float spacing = max(_RingCellSpacing, 0.015);

                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;
                float2 anchorCell = floor(camPosLS.xz / spacing);

                int halfN = (int)(gridN >> 1);
                int ix = (int)(input.instanceID % gridN) - halfN;
                int iz = (int)(input.instanceID / gridN) - halfN;
                float2 cellIndex = anchorCell + float2(ix, iz);

                // Deterministic world-locked random values per grid cell
                float3 rnd = FC26Hash32(cellIndex);

                // Cell center with gentle organic jitter; individual blades in procedural micro-sod patch
                // scatter across the FULL cell footprint so there are ZERO empty grid lanes!
                float jitterScale = (_IsProceduralPatch > 0.5) ? 0.38 : 0.92;
                float2 cellCenterXZ = (cellIndex + (rnd.xy - 0.5) * jitterScale) * spacing;

                // Distance check from cell center first for coherent patch culling
                float2 deltaCamCellXZ = cellCenterXZ - camPosLS.xz;
                float distXZ = length(deltaCamCellXZ);
                if (distXZ > _RingOuterRadius || distXZ < _RingInnerRadius)
                {
                    return false;
                }

                // Fast GPU camera cone frustum culling (keeps 2.4m 360-deg safety halo right under camera)
                if (_EnableShaderFrustumCull > 0.5 && distXZ > 2.4)
                {
                    float3 camFwdLS = normalize(mul((float3x3)_FC26_PitchWorldToLocal, _RenderCameraFwdWS.xyz) + float3(1e-5, 0, 0));
                    float3 toCellLS = normalize(float3(cellCenterXZ.x, 0.0, cellCenterXZ.y) - camPosLS);
                    if (dot(toCellLS, camFwdLS) < _FrustumMinCos)
                    {
                        return false;
                    }
                }

                // Smooth zero-pop ring crossfade envelope
                float outerFade = 1.0 - smoothstep(_RingOuterRadius * 0.75, _RingOuterRadius, distXZ);
                float innerFadeSpan = max(1.6, (_RingOuterRadius - _RingInnerRadius) * 0.22);
                float innerFade = (_RingInnerRadius > 0.01)
                    ? smoothstep(_RingInnerRadius, _RingInnerRadius + innerFadeSpan, distXZ)
                    : 1.0;
                float ringEnvelope = outerFade * innerFade;
                if (ringEnvelope <= 0.002)
                {
                    return false;
                }

                // Patch yaw rotation
                float patchAngle = rnd.z * 6.2831853;
                float s, c;
                sincos(patchAngle, s, c);

                // Compute individual blade root position inside cell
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
                    bladeLocalHeightMult = max(0.5, input.uv1.w);
                }

                float2 rootPitchXZ = cellCenterXZ + bladeScatterOffsetXZ;

                // Pitch carpet bounds check per blade
                float halfTotalW = _PitchWidth * 0.5 + _ApronMargin - 0.06;
                float halfTotalL = _PitchLength * 0.5 + _ApronMargin - 0.06;
                if (abs(rootPitchXZ.x) > halfTotalW || abs(rootPitchXZ.y) > halfTotalL)
                {
                    return false;
                }

                // Evaluate pitch mowing stripe, wear, and chalk paint at this exact blade's root!
                float stripe01;
                float2 mowerDirLocal;
                FC26EvalMowingPattern(rootPitchXZ, _PitchWidth, _PitchLength, _StripeCount, _MowingPattern, stripe01, mowerDirLocal);
                float wear = FC26EvalTurfWear(rootPitchXZ, _PitchWidth, _PitchLength, _WearIntensity);
                float chalkMask = FC26EvalChalkLineMask(rootPitchXZ, _PitchWidth, _PitchLength, _LineWidth, 0.012) * _ChalkStrength;

                // Normalize source mesh height so BOTH procedural patches AND any custom FBX grass mesh work seamlessly
                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);

                float perBladeRand = frac(rnd.x * 5.17 + bladeHash * 1.73);
                float clumpHeightScale = lerp(1.0 - _HeightVariance, 1.0 + _HeightVariance, perBladeRand) * bladeLocalHeightMult;
                clumpHeightScale *= lerp(1.0, 0.64, wear);

                float targetH = _BladeHeight * clumpHeightScale * ringEnvelope;

                // Coverage-Preserving Width Boost: widens distant ring blades smoothly so canopy stays 100% lush with zero bare gaps!
                float widthScale = (_BladeHeight / refH) * _BladeWidthScale * _RingCoverageWidthBoost
                                 * lerp(0.88, 1.18, perBladeRand) * saturate(ringEnvelope * 1.45);

                float3 scaledOS;
                scaledOS.x = input.positionOS.x * widthScale;
                scaledOS.z = input.positionOS.z * widthScale;
                scaledOS.y = height01 * targetH;

                // Rotate blade cross-section & normal by patch yaw
                float3 rotLS;
                rotLS.x = scaledOS.x * c - scaledOS.z * s;
                rotLS.z = scaledOS.x * s + scaledOS.z * c;
                rotLS.y = scaledOS.y;

                float3 rotNormLS;
                rotNormLS.x = input.normalOS.x * c - input.normalOS.z * s;
                rotNormLS.z = input.normalOS.x * s + input.normalOS.z * c;
                rotNormLS.y = input.normalOS.y;

                // Physical mower roll bend + organic per-blade outward droop (pinned at root!)
                float bendFactor = height01 * height01;
                float bladeLeanAngle = patchAngle + bladeHash * 6.2831853;
                float2 randomLeanDir = float2(cos(bladeLeanAngle), sin(bladeLeanAngle));
                float2 bendOffsetXZ = (mowerDirLocal * _MowingBend + randomLeanDir * _NaturalDroop) * (targetH * bendFactor);

                // Subtle stadium wind breeze
                float windPhase = _Time.y * _WindSpeed + dot(rootPitchXZ, float2(0.85, 0.52)) * _WindWaveScale + perBladeRand * 2.4;
                float windGust = sin(windPhase) * 0.65 + cos(windPhase * 1.73 + 1.2) * 0.35;
                float2 windOffsetXZ = float2(0.8, 0.6) * (windGust * _WindStrength * bendFactor * ringEnvelope);

                float3 rootLS = float3(rootPitchXZ.x, 0.0, rootPitchXZ.y);
                float3 rootWS = mul(_FC26_PitchLocalToWorld, float4(rootLS, 1.0)).xyz;

                // Interactive soccer ball / player cleat trampling
                float2 tramplePushWS;
                float trampleCompress, contactAO;
                FC26EvalTrampling(rootWS, tramplePushWS, trampleCompress, contactAO);

                float3 finalLS = rootLS + rotLS;
                finalLS.xz += bendOffsetXZ + windOffsetXZ;
                finalLS.y *= (1.0 - saturate(length(bendOffsetXZ) / max(targetH * 1.8, 1e-4)) * 0.18);
                finalLS.y *= (1.0 - trampleCompress * 0.80);

                float3 posWS = mul(_FC26_PitchLocalToWorld, float4(finalLS, 1.0)).xyz;
                posWS.xz += tramplePushWS * height01;

                float3 groundUpWS = normalize(mul((float3x3)_FC26_PitchLocalToWorld, float3(mowerDirLocal.x * 0.10, 1.0, mowerDirLocal.y * 0.10)));
                float3 bladeNormWS = normalize(mul((float3x3)_FC26_PitchLocalToWorld, rotNormLS));
                float3 mowerDirWS3 = mul((float3x3)_FC26_PitchLocalToWorld, float3(mowerDirLocal.x, 0.0, mowerDirLocal.y));

                outPosWS = posWS;
                outNormalWS = bladeNormWS;
                outGroundUpWS = groundUpWS;
                outHeight01 = height01;
                outDist01 = saturate(distXZ / max(_RingOuterRadius, 1.0));
                outStripe01 = stripe01;
                outChalkMask = chalkMask * (1.0 - wear * 0.32);
                outClumpRand = perBladeRand;
                outContactAO = contactAO;
                outMowerDirWS = normalize(mowerDirWS3.xz + float2(1e-5, 1e-5));
                outWear = wear;
                return true;
            }

            Varyings GrassVert(Attributes input)
            {
                Varyings o = (Varyings)0;

                float3 posWS, bladeNormWS, groundUpWS;
                float height01, dist01, stripe01, chalkMask, clumpRand, contactAO, wear;
                float2 mowerDirWS;

                bool alive = ComputeGrassInstanceVertex(
                    input, posWS, bladeNormWS, groundUpWS,
                    height01, dist01, stripe01, chalkMask, clumpRand, contactAO, mowerDirWS, wear);

                if (!alive)
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 0.0);
                    return o;
                }

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = bladeNormWS;
                o.groundUpWS = groundUpWS;
                o.uvAndHeight = float4(input.uv, height01, dist01);
                o.turfData = float4(stripe01, chalkMask, clumpRand, contactAO);
                o.mowerAndWear = float3(mowerDirWS.x, mowerDirWS.y, wear);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 ShadeSingleLightBlade(
                Light light,
                float3 N,
                float3 V,
                float2 mowerDirWS,
                half3 albedo,
                float height01,
                float roughness,
                float wear,
                float chalkMask)
            {
                float3 L = normalize(light.direction);
                float3 H = normalize(L + V);

                float wrapNdl = saturate((dot(N, L) + 0.25) / 1.25);
                float shadow = light.shadowAttenuation * light.distanceAttenuation;

                // Kajiya-Kay curved grass blade sheen
                float3 fiberAxis = normalize(float3(mowerDirWS.x * 0.45, 0.90, mowerDirWS.y * 0.45));
                float tdh = dot(fiberAxis, H);
                float sinTH = sqrt(max(0.0, 1.0 - tdh * tdh));
                float specExp = exp2(lerp(3.2, 7.8, 1.0 - roughness));
                float spec = pow(sinTH, specExp) * (1.0 - roughness) * 0.26 * smoothstep(0.15, 0.95, height01) * (1.0 - chalkMask * 0.65);

                // Sun backlit chlorophyll SSS (strictly gated by shadow so cast shadows stay crisp & deep!)
                float backView = pow(saturate(dot(V, -L)), 2.8);
                float rimGrazing = pow(1.0 - saturate(abs(dot(N, V))), 2.2) * 0.35;
                float sssFactor = (backView + rimGrazing) * _SubsurfaceScatter * smoothstep(0.1, 1.0, height01) * (1.0 - chalkMask * 0.85) * (1.0 - wear * 0.5);
                half3 sssColor = _DryTipTint.rgb * (sssFactor * 0.52);

                return (albedo * wrapNdl + spec + sssColor) * light.color * shadow;
            }

            half4 GrassFrag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float2 uv = input.uvAndHeight.xy;
                float height01 = input.uvAndHeight.z;
                float dist01 = input.uvAndHeight.w;
                float stripe01 = input.turfData.x;
                float chalkMask = input.turfData.y;
                float clumpRand = input.turfData.z;
                float contactAO = input.turfData.w;
                float2 mowerDirWS = input.mowerAndWear.xy;
                float wear = input.mowerAndWear.z;

                half4 customBladeTex = half4(1, 1, 1, 1);
                if (_UseBladeTexture > 0.5)
                {
                    customBladeTex = SAMPLE_TEXTURE2D(_BladeAlbedoAlphaMap, sampler_BladeAlbedoAlphaMap, uv);
                    clip(customBladeTex.a - _AlphaCutoff);
                }

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
                float viewGrain = dot(-viewXZ, mowerDirWS);
                float anisoShift = viewGrain * _AnisoSheen * 0.22 * (1.0 - abs(V.y) * 0.55);

                float bandBlend = saturate(stripe01 + anisoShift);
                half3 baseGreen = lerp(_LushDarkColor.rgb, _LushLightColor.rgb, lerp(0.5 - _StripeContrast, 0.5 + _StripeContrast, bandBlend));

                // Subtle center-rib shading across uv.x so even wider blades look crisp and fibrous!
                float ribShade = lerp(0.90, 1.06, 1.0 - abs(uv.x - 0.5) * 1.6);
                baseGreen *= lerp(0.86, 1.15, clumpRand) * ribShade;
                baseGreen = lerp(baseGreen, _DryTipTint.rgb, smoothstep(0.52, 1.0, height01) * lerp(0.08, 0.36, clumpRand));

                if (_UseBladeTexture > 0.5)
                {
                    baseGreen *= customBladeTex.rgb * 1.45;
                }

                if (_UseBaseGrassMap > 0.5)
                {
                    float3 posLS = mul(_FC26_PitchWorldToLocal, float4(input.positionWS, 1.0)).xyz;
                    half3 groundTint = SAMPLE_TEXTURE2D(_BaseGrassMap, sampler_BaseGrassMap, posLS.xz * _GroundTiling).rgb;
                    baseGreen *= groundTint * 1.65;
                }

                // Deep root self-occlusion gives dense turf plushness
                float rootAO = lerp(1.0 - _RootAOStrength, 1.12, pow(saturate(height01), 0.68)) * contactAO;
                baseGreen = lerp(_RootSoilColor.rgb, baseGreen, saturate(height01 * 1.55 + (1.0 - _RootAOStrength)));

                // Authentic FIFA chalk paint coating on grass blades growing on white lines
                float chalkCoat = saturate(chalkMask * smoothstep(0.04, 0.26, height01));
                half3 albedo = lerp(baseGreen, _ChalkColor.rgb, chalkCoat);

                float3 faceN = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                if (_UseBladeNormalMap > 0.5)
                {
                    float3 tsN = UnpackNormal(SAMPLE_TEXTURE2D(_BladeNormalMap, sampler_BladeNormalMap, uv));
                    faceN = normalize(faceN + float3(tsN.x, 0.0, tsN.y) * 0.45);
                }

                float normalBlend = _BladeNormalBlend * (1.0 - dist01 * 0.65) * smoothstep(0.05, 0.75, height01);
                float3 N = normalize(lerp(normalize(input.groundUpWS), faceN, normalBlend));

                float roughness = lerp(1.0 - _SpecSmoothness, 0.85, max(wear, chalkCoat));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                half3 ambient = albedo * SampleSH(N) * rootAO;
                half3 directLit = ShadeSingleLightBlade(mainLight, N, V, mowerDirWS, albedo, height01, roughness, wear, chalkCoat);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    directLit += ShadeSingleLightBlade(addLight, N, V, mowerDirWS, albedo, height01, roughness, wear, chalkCoat);
                }
                #endif

                half3 finalCol = ambient + directLit * lerp(0.52, 1.05, rootAO);
                finalCol = MixFog(finalCol, input.fogFactor);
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

                uint gridN = max((uint)_RingGridSide, 2u);
                float spacing = max(_RingCellSpacing, 0.015);
                float3 camPosLS = mul(_FC26_PitchWorldToLocal, float4(_RenderCameraPosWS.xyz, 1.0)).xyz;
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

                float outerFade = 1.0 - smoothstep(_RingOuterRadius * 0.75, _RingOuterRadius, distXZ);
                float innerFadeSpan = max(1.6, (_RingOuterRadius - _RingInnerRadius) * 0.22);
                float innerFade = (_RingInnerRadius > 0.01) ? smoothstep(_RingInnerRadius, _RingInnerRadius + innerFadeSpan, distXZ) : 1.0;
                float ringEnvelope = outerFade * innerFade;

                float refH = max(_MeshReferenceHeight, 0.001);
                float height01 = saturate((input.positionOS.y - _MeshMinY) / refH);
                float targetH = _BladeHeight * ringEnvelope;
                float widthScale = (_BladeHeight / refH) * _BladeWidthScale * _RingCoverageWidthBoost * saturate(ringEnvelope * 1.45);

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
