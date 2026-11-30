#ifndef FC26_PITCH_COMMON_INCLUDED
#define FC26_PITCH_COMMON_INCLUDED

// =============================================================================
// FC26 Pitch Turf Pro - Unified Turf Markings, Dual-Scale Anti-Tile Texture,
// Mowing Anisotropy & Shared Lighting Library.
// Sharing the EXACT same albedo + lighting math between FC26PitchSurface.shader
// and FC26GrassBlades.shader guarantees ZERO concentric ring brightness seams!
// =============================================================================

int _FC26_TrampleCount;
float4 _FC26_TrampleSpheres[8];
float4x4 _FC26_PitchWorldToLocal;
float4x4 _FC26_PitchLocalToWorld;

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

// Rotates UV by ~34 degrees for dual-scale anti-tiling macro breakup
float2 FC26RotateUV34(float2 uv)
{
    const float c = 0.82903757;
    const float s = 0.55919290;
    return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
}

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

// =============================================================================
// Exact IFAB / FIFA Law 1 Soccer Pitch Markings Signed Distance (meters)
// =============================================================================
float FC26GetPitchLineCenterDist(float2 pitchXZ, float pitchWidth, float pitchLength, float halfLineW)
{
    float halfW = pitchWidth * 0.5;
    float halfL = pitchLength * 0.5;
    float2 p = abs(pitchXZ);

    float d = 1e5;

    // 1. Touchlines & Goal lines
    d = min(d, FC26DistSegmentAxisY(p, halfW, 0.0, halfL));
    d = min(d, FC26DistSegmentAxisX(p, halfL, 0.0, halfW));

    // 2. Halfway line
    d = min(d, FC26DistSegmentAxisX(p, 0.0, 0.0, halfW));

    // 3. Center circle (R = 9.15m) & Center spot (R = 0.11m filled)
    float centerDist = length(p);
    d = min(d, abs(centerDist - 9.15));
    d = min(d, max(0.0, centerDist - (0.11 - halfLineW)));

    // 4. Penalty Area (40.32m x 16.5m)
    float penHalfW = min(20.16, halfW - 1.0);
    float penDepth = min(16.5, halfL * 0.42);
    float penFrontZ = halfL - penDepth;
    d = min(d, FC26DistSegmentAxisX(p, penFrontZ, 0.0, penHalfW));
    d = min(d, FC26DistSegmentAxisY(p, penHalfW, penFrontZ, halfL));

    // 5. Goal Area / 6-Yard Box (18.32m x 5.5m)
    float sixHalfW = min(9.16, penHalfW * 0.6);
    float sixDepth = min(5.5, penDepth * 0.45);
    float sixFrontZ = halfL - sixDepth;
    d = min(d, FC26DistSegmentAxisX(p, sixFrontZ, 0.0, sixHalfW));
    d = min(d, FC26DistSegmentAxisY(p, sixHalfW, sixFrontZ, halfL));

    // 6. Penalty Spot (11.0m from goal line)
    float penSpotDistFromGoal = min(11.0, penDepth * 0.72);
    float2 penSpot = float2(0.0, halfL - penSpotDistFromGoal);
    float distToSpot = length(p - penSpot);
    d = min(d, max(0.0, distToSpot - (0.11 - halfLineW)));

    // 7. Penalty Arc (R = 9.15m outside penalty area)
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

    // 8. Corner Arcs (R = 1.0m)
    float2 corner = float2(halfW, halfL);
    float dCorner = (p.x <= halfW && p.y <= halfL)
        ? abs(length(p - corner) - 1.0)
        : 1e5;
    d = min(d, dCorner);

    // 9. Technical 9.15m coaching marks outside boundary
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

// =============================================================================
// FC26 Mowing Pattern & Physical Grass Fiber Lean Direction
// =============================================================================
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
    float softEdge = 0.12;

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

// =============================================================================
// Subtle Match-Day Turf Wear (Low-frequency only -> zero distance shimmer!)
// =============================================================================
float FC26EvalTurfWear(float2 pitchXZ, float pitchWidth, float pitchLength, float wearIntensity)
{
    if (wearIntensity <= 0.001) return 0.0;

    float halfL = pitchLength * 0.5;
    float2 p = abs(pitchXZ);

    float2 goalMouthDelta = (p - float2(0.0, halfL - 1.25)) / float2(3.8, 2.1);
    float goalWear = exp(-dot(goalMouthDelta, goalMouthDelta) * 1.5);

    float2 penSpotDelta = (p - float2(0.0, halfL - 11.0)) / float2(1.2, 1.2);
    float penWear = exp(-dot(penSpotDelta, penSpotDelta) * 1.8) * 0.45;

    // Low-frequency organic modulation ONLY (0.8m+ scale, never sub-pixel!)
    float n = FC26Fbm2(pitchXZ * 0.65);
    return saturate((goalWear + penWear) * lerp(0.55, 1.15, n) * wearIntensity);
}

// =============================================================================
// Interactive Ball & Player Cleat Trampling + Soft Contact AO
// =============================================================================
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
            float influenceR = radius * 1.45;
            if (distXZ < influenceR)
            {
                float t = 1.0 - saturate(distXZ / influenceR);
                float smoothT = t * t * (3.0 - 2.0 * t) * heightGate;
                float2 dir = distXZ > 1e-4 ? (deltaXZ / distXZ) : float2(0.0, 1.0);
                pushXZ += dir * (smoothT * radius * 0.36);
                compress01 = max(compress01, smoothT * 0.72);
            }

            float aoR = radius * 1.85;
            if (distXZ < aoR)
            {
                float aoT = 1.0 - saturate(distXZ / aoR);
                contactAO = min(contactAO, lerp(1.0, 0.58, aoT * aoT * heightGate));
            }
        }
    }
}

// =============================================================================
// Shared Dual-Scale Anti-Tile Albedo Modulation (Zero Black Spots, Zero Grid!)
// Normalizes texture sample around its mean so Linear color space NEVER double-darkens!
// =============================================================================
half3 FC26ApplyGroundTextureDetail(half3 baseStripeGreen, half3 fineTexLinear, half3 macroTexLinear, float useTex)
{
    if (useTex < 0.5)
        return baseStripeGreen;

    half3 blendedTex = lerp(fineTexLinear, macroTexLinear, 0.38);
    float texLuma = max(dot(blendedTex, half3(0.2126, 0.7152, 0.0722)), 0.04);
    float refLuma = 0.232;
    // Expressive botanical turf clumping contrast around 1.0 without ever producing dark spots
    float normalizedRatio = (texLuma / refLuma) - 1.0;
    float detailGain = clamp(1.0 + normalizedRatio * 1.55, 0.78, 1.22);
    half3 chromaTint = clamp(blendedTex / max(texLuma, 0.04), 0.75, 1.25);
    half3 detailed = baseStripeGreen * detailGain;
    return lerp(detailed, baseStripeGreen * chromaTint * 0.42 * detailGain, 0.20);
}

// =============================================================================
// Shared Single-Light FC26 Turf BRDF (Used identically by Ground & 3D Blades!)
// =============================================================================
half3 FC26ShadeTurfLightUnified(
    Light light,
    float3 N,
    float3 V,
    float2 mowerDirWS,
    half3 albedo,
    half3 tipTint,
    float roughness,
    float sssStrength,
    float sssMask,
    float wear,
    float chalkMask)
{
    float3 L = normalize(light.direction);
    float3 H = normalize(L + V);

    float wrapNdl = saturate((dot(N, L) + 0.26) / 1.26);
    float shadow = light.shadowAttenuation * light.distanceAttenuation;

    // Anisotropic mowed grass fiber highlight
    float3 fiberAxis = normalize(float3(mowerDirWS.x * 0.40, 0.92, mowerDirWS.y * 0.40));
    float tdh = dot(fiberAxis, H);
    float sinTH = sqrt(max(0.0, 1.0 - tdh * tdh));
    float specExp = exp2(lerp(3.0, 7.0, 1.0 - roughness));
    float spec = pow(sinTH, specExp) * (1.0 - roughness) * 0.16 * (1.0 - wear * 0.6) * (1.0 - chalkMask * 0.7);

    // Warm chlorophyll backlit translucency (strictly gated by shadow!)
    float backView = pow(saturate(dot(V, -L)), 2.8);
    float sss = backView * sssStrength * sssMask * (1.0 - chalkMask * 0.85) * (1.0 - wear * 0.5);
    half3 sssCol = tipTint * (sss * 0.38);

    return (albedo * wrapNdl + spec + sssCol) * light.color * shadow;
}

#endif // FC26_PITCH_COMMON_INCLUDED
