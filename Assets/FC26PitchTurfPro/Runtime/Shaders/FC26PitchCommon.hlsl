#ifndef FC26_PITCH_COMMON_INCLUDED
#define FC26_PITCH_COMMON_INCLUDED

// =============================================================================
// FC26 Pitch Turf Pro - Unified Anti-Tile Stochastic Sampling, Full-Pitch Macro
// Dark/Light/Earthy-Yellow Variation, View-Dependent Grass Swirl Grain & BRDF
// =============================================================================

int _FC26_TrampleCount;
float4 _FC26_TrampleSpheres[8];
float4x4 _FC26_PitchWorldToLocal;
float4x4 _FC26_PitchLocalToWorld;
float _FC26_UseCustomTime;
float _FC26_CustomTimeSeconds;

float FC26GetWindTime()
{
    return (_FC26_UseCustomTime > 0.5) ? _FC26_CustomTimeSeconds : _Time.y;
}

float FC26Hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 FC26Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float3 FC26Hash32(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return frac((p3.xxy + p3.yzz) * p3.zyx);
}

float FC26ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = FC26Hash12(i + float2(0.0, 0.0));
    float b = FC26Hash12(i + float2(1.0, 0.0));
    float c = FC26Hash12(i + float2(0.0, 1.0));
    float d = FC26Hash12(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float FC26Fbm2(float2 p)
{
    float v = 0.0;
    v += 0.65 * FC26ValueNoise(p);
    v += 0.35 * FC26ValueNoise(p * 2.13 + float2(17.3, 9.2));
    return v;
}

float2 FC26RotateUV(float2 uv, float cosA, float sinA)
{
    return float2(uv.x * cosA - uv.y * sinA, uv.x * sinA + uv.y * cosA);
}

// =============================================================================
// Triangle-Simplex Stochastic Texture Bombing (Deliot & Heitz / Frostbite style)
// Completely eliminates periodic tiling grids across 105m x 68m while preserving
// exact hardware 16x anisotropic mipmap derivatives via SAMPLE_TEXTURE2D_GRAD!
// =============================================================================
void FC26GetSimplexStochasticGrid(
    float2 uv,
    out float2 uv0, out float2 uv1, out float2 uv2,
    out float3 weights)
{
    // Skew 2D space into equilateral simplex triangles (cell scale ~ 2.2 tiles)
    float2 gridUV = uv * 0.42;
    float2 skewUV = float2(gridUV.x + gridUV.y * 0.57735027, gridUV.y * 1.15470054);

    float2 baseId = floor(skewUV);
    float2 fracUV = frac(skewUV);

    float3 bar = float3(1.0 - fracUV.x - fracUV.y, fracUV.x, fracUV.y);
    float2 v0, v1, v2;
    if (bar.x >= 0.0)
    {
        v0 = baseId;
        v1 = baseId + float2(1.0, 0.0);
        v2 = baseId + float2(0.0, 1.0);
        weights = bar;
    }
    else
    {
        v0 = baseId + float2(1.0, 1.0);
        v1 = baseId + float2(0.0, 1.0);
        v2 = baseId + float2(1.0, 0.0);
        weights = float3(-bar.x, 1.0 - bar.y, 1.0 - bar.z);
    }

    // Sharpen blend weights slightly to preserve crisp blade contrast inside cells
    weights = pow(max(weights, 0.0001), 2.2);
    weights /= (weights.x + weights.y + weights.z);

    uv0 = uv + FC26Hash22(v0) * 7.13;
    uv1 = uv + FC26Hash22(v1) * 7.13;
    uv2 = uv + FC26Hash22(v2) * 7.13;
}

half4 FC26SampleStochasticGrad(TEXTURE2D_PARAM(tex, samp), float2 uv, float2 ddxUV, float2 ddyUV)
{
    float2 uv0, uv1, uv2;
    float3 w;
    FC26GetSimplexStochasticGrid(uv, uv0, uv1, uv2, w);

    half4 s0 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv0, ddxUV, ddyUV);
    half4 s1 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv1, ddxUV, ddyUV);
    half4 s2 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv2, ddxUV, ddyUV);
    return s0 * w.x + s1 * w.y + s2 * w.z;
}

// Vertex-shader friendly stochastic lookup (explicit LOD 0)
half4 FC26SampleStochasticLOD0(TEXTURE2D_PARAM(tex, samp), float2 uv)
{
    float2 uv0, uv1, uv2;
    float3 w;
    FC26GetSimplexStochasticGrid(uv, uv0, uv1, uv2, w);

    half4 s0 = SAMPLE_TEXTURE2D_LOD(tex, samp, uv0, 0);
    half4 s1 = SAMPLE_TEXTURE2D_LOD(tex, samp, uv1, 0);
    half4 s2 = SAMPLE_TEXTURE2D_LOD(tex, samp, uv2, 0);
    return s0 * w.x + s1 * w.y + s2 * w.z;
}

// =============================================================================
// Full-Pitch Non-Repeating Macro Variation & Earthy-Yellow Spots Evaluation
// MacroMap channels:
//   R = Dark Green (0) <-> Light Green (1)
//   G = Medium mottled turf density
//   B = Earthy-Yellow / Dry Thatch / Sandy-Loam Spot Mask [0..1]
// =============================================================================
void FC26EvalMacroAndEarthyVariation(
    float2 pitchXZ,
    float pitchWidth,
    float pitchLength,
    float apronMargin,
    half3 macroTexSample,
    half3 detailMacroSample,
    float macroStrength,
    float earthyStrength,
    half3 darkPatchTint,
    half3 lightPatchTint,
    half3 earthySpotColor,
    inout half3 inoutGrassCol,
    out float outEarthySpotMask,
    out float outMacroLushness)
{
    float greenVar = saturate(macroTexSample.r * 0.62 + macroTexSample.g * 0.26 + detailMacroSample.g * 0.12);
    outMacroLushness = greenVar;

    // Pure warm-olive sunlit turf modulation matching EA FC26 broadcast colorimetry
    half3 multDark = half3(0.84, 0.86, 0.78);
    half3 multLight = half3(1.16, 1.13, 1.04);
    half3 greenMult = lerp(multDark, multLight, greenVar);
    half3 userRatio = lerp(darkPatchTint, lightPatchTint, greenVar) * 2.22;
    half3 combinedMult = lerp(greenMult, userRatio, 0.35);
    inoutGrassCol = lerp(inoutGrassCol, inoutGrassCol * combinedMult, saturate(macroStrength));

    // Subtle warm golden-olive dry turf wear pockets
    float rawSpot = macroTexSample.b * lerp(0.72, 1.28, detailMacroSample.b);
    float spotMask = saturate((rawSpot - 0.24) * 1.25) * saturate(earthyStrength);
    outEarthySpotMask = spotMask;

    inoutGrassCol = lerp(inoutGrassCol, earthySpotColor, spotMask * 0.55);
}

// =============================================================================
// Multi-Scale Grass Fiber Swirl / Clump Orientation Evaluation
// Gives the turf authentic view-angle-dependent light/dark texture shifts as
// you orbit or rotate the camera!
// =============================================================================
void FC26EvalFiberSwirlFlow(
    half3 flowClumpSample,
    half3 flowBroadSample,
    float2 mowerDirLocal,
    float swirlWeight,
    out float2 outFiberDirLocal,
    out float  outClumpSheenMask)
{
    float2 swirlClump = (flowClumpSample.rg * 2.0 - 1.0);
    float2 swirlBroad = (flowBroadSample.rg * 2.0 - 1.0);
    float2 organicSwirl = normalize(swirlClump * 0.62 + swirlBroad * 0.38 + float2(1e-5, 1e-5));

    // Blend organic turf growth/trample swirl with mower roll direction
    outFiberDirLocal = normalize(lerp(mowerDirLocal, organicSwirl, saturate(swirlWeight)) + float2(1e-5, 1e-5));
    outClumpSheenMask = lerp(0.55, 1.25, saturate(flowClumpSample.b * 0.65 + flowBroadSample.b * 0.35));
}

// =============================================================================
// FIFA Law 1 Markings Signed Distance (meters)
// =============================================================================
float FC26DistSegmentAxisX(float2 p, float yVal, float xMin, float xMax)
{
    float dx = max(max(xMin - p.x, 0.0), p.x - xMax);
    float dy = p.y - yVal;
    return sqrt(dx * dx + dy * dy);
}

float FC26DistSegmentAxisY(float2 p, float xVal, float yMin, float yMax)
{
    float dx = p.x - xVal;
    float dy = max(max(yMin - p.y, 0.0), p.y - yMax);
    return sqrt(dx * dx + dy * dy);
}

float FC26GetPitchLineCenterDist(float2 pitchXZ, float pitchWidth, float pitchLength, float halfLineW)
{
    float halfW = pitchWidth * 0.5;
    float halfL = pitchLength * 0.5;
    float2 p = abs(pitchXZ);

    float d = 1e5;
    d = min(d, FC26DistSegmentAxisY(p, halfW, 0.0, halfL));
    d = min(d, FC26DistSegmentAxisX(p, halfL, 0.0, halfW));
    d = min(d, FC26DistSegmentAxisX(p, 0.0, 0.0, halfW));

    float centerDist = length(p);
    d = min(d, abs(centerDist - 9.15));
    d = min(d, max(0.0, centerDist - (0.11 - halfLineW)));

    float penHalfW = min(20.16, halfW - 1.0);
    float penDepth = min(16.5, halfL * 0.42);
    float penFrontZ = halfL - penDepth;
    d = min(d, FC26DistSegmentAxisX(p, penFrontZ, 0.0, penHalfW));
    d = min(d, FC26DistSegmentAxisY(p, penHalfW, penFrontZ, halfL));

    float sixHalfW = min(9.16, penHalfW * 0.6);
    float sixDepth = min(5.5, penDepth * 0.45);
    float sixFrontZ = halfL - sixDepth;
    d = min(d, FC26DistSegmentAxisX(p, sixFrontZ, 0.0, sixHalfW));
    d = min(d, FC26DistSegmentAxisY(p, sixHalfW, sixFrontZ, halfL));

    float penSpotDistFromGoal = min(11.0, penDepth * 0.72);
    float2 penSpot = float2(0.0, halfL - penSpotDistFromGoal);
    float distToSpot = length(p - penSpot);
    d = min(d, max(0.0, distToSpot - (0.11 - halfLineW)));

    float arcRadius = 9.15;
    float dyBox = penSpot.y - penFrontZ;
    if (arcRadius > dyBox + 0.05)
    {
        float arcEndX = sqrt(max(0.0, arcRadius * arcRadius - dyBox * dyBox));
        float dArc = (p.y <= penFrontZ)
            ? abs(distToSpot - arcRadius)
            : length(p - float2(arcEndX, penFrontZ));
        d = min(d, dArc);
    }

    float2 corner = float2(halfW, halfL);
    float dCorner = (p.x <= halfW && p.y <= halfL)
        ? abs(length(p - corner) - 1.0)
        : 1e5;
    d = min(d, dCorner);

    float nineFifteenMarkX = halfW - 9.15;
    if (nineFifteenMarkX > 0.0)
    {
        d = min(d, FC26DistSegmentAxisY(p, nineFifteenMarkX, halfL + 0.25, halfL + 0.65));
        d = min(d, FC26DistSegmentAxisX(p, halfL - 9.15, halfW + 0.25, halfW + 0.65));
    }

    return d;
}

float FC26EvalChalkLineMask(float2 pitchXZ, float pitchWidth, float pitchLength, float lineWidth, float filterWidth)
{
    float halfLineW = lineWidth * 0.5;
    float d = FC26GetPitchLineCenterDist(pitchXZ, pitchWidth, pitchLength, halfLineW);
    float aa = max(filterWidth, 0.008);
    return saturate(1.0 - smoothstep(halfLineW - aa, halfLineW + aa, d));
}

void FC26EvalMowingPattern(
    float2 pitchXZ,
    float pitchWidth,
    float pitchLength,
    float stripeCount,
    int patternMode,
    out float stripe01,
    out float2 mowerDirXZ)
{
    float bandsZ = max(2.0, stripeCount);
    float bandWidthZ = pitchLength / bandsZ;
    float softEdge = 0.14;

    if (patternMode == 1)
    {
        float coordZ = (pitchXZ.y + pitchLength * 0.5) / max(bandWidthZ, 0.5);
        float bandsX = max(2.0, round(pitchWidth / max(bandWidthZ, 0.5)));
        float bandWidthX = pitchWidth / bandsX;
        float coordX = (pitchXZ.x + pitchWidth * 0.5) / max(bandWidthX, 0.5);

        float cellZ = floor(coordZ);
        float cellX = floor(coordX);
        float fZ = frac(coordZ);
        float fX = frac(coordX);

        float edgeZ = smoothstep(0.0, softEdge / bandWidthZ, fZ) * (1.0 - smoothstep(1.0 - softEdge / bandWidthZ, 1.0, fZ));
        float edgeX = smoothstep(0.0, softEdge / bandWidthX, fX) * (1.0 - smoothstep(1.0 - softEdge / bandWidthX, 1.0, fX));

        float parity = fmod(abs(cellZ + cellX), 2.0);
        stripe01 = lerp(0.5, parity, edgeZ * edgeX);
        mowerDirXZ = normalize(lerp(float2(0.0, 1.0), float2(1.0, 0.0), stripe01) + float2(1e-4, 1e-4));
    }
    else if (patternMode == 2)
    {
        float ringWidth = max(bandWidthZ, 1.0);
        float rCoord = length(pitchXZ) / ringWidth;
        float rCell = floor(rCoord);
        float rFrac = frac(rCoord);
        float edgeR = smoothstep(0.0, softEdge / ringWidth, rFrac) * (1.0 - smoothstep(1.0 - softEdge / ringWidth, 1.0, rFrac));
        float parity = fmod(rCell, 2.0);
        stripe01 = lerp(0.5, parity, edgeR);
        float2 radial = length(pitchXZ) > 1e-3 ? normalize(pitchXZ) : float2(0.0, 1.0);
        float2 tang = float2(-radial.y, radial.x);
        mowerDirXZ = lerp(tang, -tang, stripe01);
    }
    else if (patternMode == 3)
    {
        float2 rotP = float2(pitchXZ.x + pitchXZ.y, pitchXZ.y - pitchXZ.x) * 0.70710678;
        float dWidth = max(bandWidthZ, 1.0);
        float c1 = floor(rotP.x / dWidth);
        float c2 = floor(rotP.y / dWidth);
        float parity = fmod(abs(c1 + c2), 2.0);
        stripe01 = parity;
        mowerDirXZ = lerp(normalize(float2(1.0, 1.0)), normalize(float2(-1.0, 1.0)), stripe01);
    }
    else
    {
        float coordZ = (pitchXZ.y + pitchLength * 0.5) / max(bandWidthZ, 0.5);
        float cellZ = floor(coordZ);
        float fZ = frac(coordZ);
        float sw = saturate(softEdge / max(bandWidthZ, 0.5));
        float edge = smoothstep(0.0, sw, fZ) * (1.0 - smoothstep(1.0 - sw, 1.0, fZ));
        float parity = fmod(abs(cellZ), 2.0);
        stripe01 = lerp(0.5, parity, edge);
        mowerDirXZ = normalize(float2(0.04, lerp(-1.0, 1.0, stripe01)));
    }
}

void FC26EvalTrampling(float3 worldPos, out float2 pushXZ, out float compress01, out float contactAO)
{
    pushXZ = float2(0.0, 0.0);
    compress01 = 0.0;
    contactAO = 1.0;

    int count = min(_FC26_TrampleCount, 8);
    [loop]
    for (int i = 0; i < count; i++)
    {
        float4 sph = _FC26_TrampleSpheres[i];
        float radius = max(sph.w, 0.04);
        float2 deltaXZ = worldPos.xz - sph.xz;
        float distXZ = length(deltaXZ);
        float heightAboveGround = max(0.0, sph.y - worldPos.y - radius * 0.85);

        float heightGate = 1.0 - saturate(heightAboveGround / (radius * 2.5));
        if (heightGate > 0.001)
        {
            float influenceR = radius * 1.50;
            if (distXZ < influenceR)
            {
                float t = 1.0 - saturate(distXZ / influenceR);
                float smoothT = t * t * (3.0 - 2.0 * t) * heightGate;
                float2 dir = distXZ > 1e-4 ? (deltaXZ / distXZ) : float2(0.0, 1.0);
                pushXZ += dir * (smoothT * radius * 0.42);
                compress01 = max(compress01, smoothT * 0.74);
            }

            float aoR = radius * 1.90;
            if (distXZ < aoR)
            {
                float aoT = 1.0 - saturate(distXZ / aoR);
                contactAO = min(contactAO, lerp(1.0, 0.56, aoT * aoT * heightGate));
            }
        }
    }
}

float FC26ApplyFineBladeTextureDetailScalar(half3 stochasticTexLinear)
{
    float texLuma = max(dot(stochasticTexLinear, half3(0.2126, 0.7152, 0.0722)), 0.04);
    float refLuma = 0.245;
    float normalizedRatio = (texLuma / refLuma) - 1.0;
    return clamp(1.0 + normalizedRatio * 0.95, 0.88, 1.12);
}

half3 FC26ApplyFineBladeTextureDetail(half3 baseCol, half3 stochasticTexLinear, float useTex)
{
    if (useTex < 0.5)
        return baseCol;

    return baseCol * FC26ApplyFineBladeTextureDetailScalar(stochasticTexLinear);
}

// =============================================================================
// Shared View-Dependent Fiber Color Shift (Camera Orbit/Yaw Anisotropic Grain!)
// When rotating the camera, grass clumps tilted WITH the view ray brighten with
// silvery chlorophyll sheen, while clumps tilted AGAINST the view ray deepen!
// =============================================================================
half3 FC26ApplyViewDependentFiberShift(
    half3 baseCol,
    float3 V,
    float2 fiberDirWS,
    float clumpSheenMask,
    float viewShiftStrength,
    float earthyMask)
{
    float2 viewXZ = normalize(V.xz + float2(1e-5, 1e-5));
    float angleGate = 1.0 - pow(max(saturate(abs(V.y)), 1e-4), 2.4) * 0.55;
    float grainAlign = dot(-viewXZ, fiberDirWS); // [-1 .. +1] as camera rotates 360 deg!

    float shift = grainAlign * viewShiftStrength * clumpSheenMask * angleGate * (1.0 - earthyMask * 0.65);

    // Velvety warm golden-olive directional grass grain shift when rotating camera (pure warm chlorophyll, zero pale blue!)
    half3 warmSunlitGreen = baseCol * half3(1.14, 1.15, 0.94);
    half3 deepVelvetGreen = baseCol * half3(0.86, 0.88, 0.84);

    if (shift >= 0.0)
        return lerp(baseCol, warmSunlitGreen, saturate(shift * 0.72));
    else
        return lerp(baseCol, deepVelvetGreen, saturate(-shift * 0.72));
}

// =============================================================================
// Shared Single-Light FC26 Turf BRDF (Used identically by Ground & 3D Blades!)
// =============================================================================
half3 FC26ShadeTurfLightUnified(
    Light light,
    float3 N,
    float3 V,
    float2 fiberDirWS,
    half3 albedo,
    half3 tipTint,
    float roughness,
    float sssStrength,
    float sssMask,
    float earthyMask,
    float chalkMask)
{
    float3 L = normalize(light.direction);
    float3 H = normalize(L + V);

    float wrapNdl = saturate((dot(N, L) + 0.26) / 1.26);
    // Translucent chlorophyll canopy transmits warm diffused sunlight even inside cast shadows,
    // preventing harsh black shadow blotches when grass self-shadows or goal shadows fall on turf!
    float rawShadow = light.shadowAttenuation;
    float translucentShadow = lerp(0.32, 1.0, rawShadow) * light.distanceAttenuation;

    // Anisotropic grass fiber specular tinted by warm chlorophyll
    float3 fiberAxis = normalize(float3(fiberDirWS.x * 0.48, 0.88, fiberDirWS.y * 0.48));
    float tdh = clamp(dot(fiberAxis, H), -0.9999, 0.9999);
    float sinTH = sqrt(max(1e-4, 1.0 - tdh * tdh));
    float specExp = exp2(lerp(2.6, 6.2, 1.0 - roughness));
    float specFactor = pow(sinTH, specExp) * (1.0 - roughness) * 0.12 * (1.0 - earthyMask * 0.65) * (1.0 - chalkMask * 0.75);
    half3 specCol = lerp(albedo * 2.8, tipTint * 1.15, 0.45) * specFactor * rawShadow;

    float backDot = max(saturate(dot(V, -L)), 1e-4);
    float backView = (dot(V, -L) > 0.001) ? pow(backDot, 2.6) : 0.0;
    float sss = backView * sssStrength * sssMask * (1.0 - chalkMask * 0.85) * (1.0 - earthyMask * 0.55);
    half3 sssCol = tipTint * (sss * 0.34 * lerp(0.25, 1.0, rawShadow));

    return (albedo * wrapNdl * translucentShadow + (specCol + sssCol) * light.distanceAttenuation) * light.color;
}

// =============================================================================
// Shared Two-Layer Natural Stadium Wind Gusts + Per-Blade Micro-Flutter
// Used identically by GrassVert and GrassShadowVert so soft blade shadows sway
// in sync with 3D blades at frame-accurate 30fps/60fps!
// =============================================================================
float2 FC26EvalBladeWindOffset(
    float2 rootPitchXZ,
    float perBladeRand,
    float windSpeed,
    float windStrength,
    float windWaveScale,
    float bendFactor,
    float heightKeep)
{
    float t = FC26GetWindTime() * windSpeed;
    float2 windDir = float2(0.83205, 0.55470);
    float2 crossDir = float2(-0.55470, 0.83205);

    // Rolling stadium breeze gusts across the turf
    float spatialGust = FC26ValueNoise(rootPitchXZ * 0.22 - windDir * (t * 0.38));
    float travelWave = sin(dot(rootPitchXZ, windDir) * windWaveScale - t * 1.45 + spatialGust * 2.2);
    float gustEnvelope = lerp(0.35, 1.35, spatialGust);

    // Subtle individual blade tip flutter so neighboring blades never move robotically
    float microFlutter = sin(t * 2.85 + perBladeRand * 6.2831853) * 0.35
                       + cos(t * 4.10 + perBladeRand * 11.73) * 0.18;
    float crossFlutter = sin(t * 2.30 + perBladeRand * 9.42) * 0.22;

    float mainDisp = (travelWave * gustEnvelope * 0.85 + microFlutter) * windStrength * bendFactor * heightKeep;
    float sideDisp = crossFlutter * windStrength * bendFactor * heightKeep;
    return windDir * mainDisp + crossDir * sideDisp;
}

#endif // FC26_PITCH_COMMON_INCLUDED
