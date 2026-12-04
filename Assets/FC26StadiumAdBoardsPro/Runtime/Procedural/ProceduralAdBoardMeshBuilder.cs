using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FC26StadiumAdBoardsPro
{
    /// <summary>
    /// Builds modular FIFA / EA Sports FC style pitch-side LED perimeter advertising cabinets:
    /// - Submesh 0: Recessed, backward-tilted (7.5 deg) active SMD LED matrix ribbon with continuous UVs.
    /// - Submesh 1: Top EPDM rounded player-safety foam cushion, front sun/rain louver visor,
    ///              anodized aluminium cabinet chassis, rear galvanized steel A-frame kickstands,
    ///              ground ballast rails, IP65 power/signal boxes & interconnect conduits.
    /// </summary>
    public static class ProceduralAdBoardMeshBuilder
    {
        private class MeshAccum
        {
            public readonly List<Vector3> verts = new List<Vector3>(16384);
            public readonly List<Vector3> norms = new List<Vector3>(16384);
            public readonly List<Vector4> tangs = new List<Vector4>(16384);
            public readonly List<Vector2> uvs0 = new List<Vector2>(16384);
            public readonly List<Vector2> uvs1 = new List<Vector2>(16384);
            public readonly List<Color> cols = new List<Color>(16384);
            public readonly List<int> trisLED = new List<int>(8192);
            public readonly List<int> trisHW = new List<int>(32768);

            // Quad corners when facing FROM the front normal N:
            // v0 = bottom-left, v1 = bottom-right, v2 = top-right, v3 = top-left
            public void AddQuad(
                Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
                Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3,
                Vector2 extra0, Vector2 extra1, Vector2 extra2, Vector2 extra3,
                Color col, bool isLEDScreen)
            {
                Vector3 edgeR = v1 - v0;
                Vector3 edgeU = v3 - v0;
                Vector3 n = Vector3.Cross(edgeU, edgeR);
                if (n.sqrMagnitude < 1e-10f) return;
                n.Normalize();

                Vector3 tDir = edgeR.sqrMagnitude > 1e-8f ? edgeR.normalized : Vector3.right;
                Vector4 tan = new Vector4(tDir.x, tDir.y, tDir.z, 1f);

                int baseIdx = verts.Count;
                verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
                norms.Add(n);  norms.Add(n);  norms.Add(n);  norms.Add(n);
                tangs.Add(tan); tangs.Add(tan); tangs.Add(tan); tangs.Add(tan);
                uvs0.Add(uv0); uvs0.Add(uv1); uvs0.Add(uv2); uvs0.Add(uv3);
                uvs1.Add(extra0); uvs1.Add(extra1); uvs1.Add(extra2); uvs1.Add(extra3);
                cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);

                List<int> dst = isLEDScreen ? trisLED : trisHW;
                dst.Add(baseIdx + 0); dst.Add(baseIdx + 3); dst.Add(baseIdx + 2);
                dst.Add(baseIdx + 0); dst.Add(baseIdx + 2); dst.Add(baseIdx + 1);
            }

            // Oriented box in local cabinet frame (origin, R = right along board, U = up, B = backward away from pitch)
            public void AddOrientedBox(
                Vector3 center, Vector3 axisR, Vector3 axisU, Vector3 axisB,
                Vector3 halfExtents, Color col, float uvScale = 1.0f)
            {
                Vector3 r = axisR * halfExtents.x;
                Vector3 u = axisU * halfExtents.y;
                Vector3 b = axisB * halfExtents.z;

                // 8 corners: f = front (-b), k = back (+b)
                Vector3 fBL = center - r - u - b;
                Vector3 fBR = center + r - u - b;
                Vector3 fTR = center + r + u - b;
                Vector3 fTL = center - r + u - b;

                Vector3 kBL = center - r - u + b;
                Vector3 kBR = center + r - u + b;
                Vector3 kTR = center + r + u + b;
                Vector3 kTL = center - r + u + b;

                float wR = halfExtents.x * 2f * uvScale;
                float wU = halfExtents.y * 2f * uvScale;
                float wB = halfExtents.z * 2f * uvScale;
                Vector2 z2 = Vector2.zero;

                // Front (-B)
                AddQuad(fBL, fBR, fTR, fTL, new Vector2(0, 0), new Vector2(wR, 0), new Vector2(wR, wU), new Vector2(0, wU), z2, z2, z2, z2, col, false);
                // Back (+B, viewed from behind: right is -R)
                AddQuad(kBR, kBL, kTL, kTR, new Vector2(0, 0), new Vector2(wR, 0), new Vector2(wR, wU), new Vector2(0, wU), z2, z2, z2, z2, col, false);
                // Top (+U)
                AddQuad(fTL, fTR, kTR, kTL, new Vector2(0, 0), new Vector2(wR, 0), new Vector2(wR, wB), new Vector2(0, wB), z2, z2, z2, z2, col, false);
                // Bottom (-U)
                AddQuad(kBL, kBR, fBR, fBL, new Vector2(0, 0), new Vector2(wR, 0), new Vector2(wR, wB), new Vector2(0, wB), z2, z2, z2, z2, col, false);
                // Left (-R)
                AddQuad(kBL, fBL, fTL, kTL, new Vector2(0, 0), new Vector2(wB, 0), new Vector2(wB, wU), new Vector2(0, wU), z2, z2, z2, z2, col, false);
                // Right (+R)
                AddQuad(fBR, kBR, kTR, fTR, new Vector2(0, 0), new Vector2(wB, 0), new Vector2(wB, wU), new Vector2(0, wU), z2, z2, z2, z2, col, false);
            }
        }

        private static readonly Color ColTopCushion = new Color(1f, 0f, 0f, 0f);
        private static readonly Color ColSafetyStripe = new Color(1f, 0f, 0f, 0.88f);
        private static readonly Color ColChassis = new Color(0f, 1f, 0f, 0f);
        private static readonly Color ColSteelStrut = new Color(0f, 0f, 1f, 0f);

        /// <summary>
        /// Builds a standalone 1.60m single modular stadium LED cabinet mesh (for prefab preview or custom inspection).
        /// </summary>
        public static Mesh BuildSingleCabinetMesh(FC26AdBoardDimensions dims)
        {
            var acc = new MeshAccum();
            float halfLen = Mathf.Max(0.4f, dims.cabinetModuleLength * 0.5f);
            AppendStraightRun(
                acc,
                new Vector3(-halfLen, 0f, 0f),
                new Vector3(halfLen, 0f, 0f),
                Vector3.back, // Facing -Z toward viewer
                dims,
                includeRearStruts: true,
                startArcMeters: 0f,
                totalPerimeterMeters: Mathf.Max(dims.cabinetModuleLength, 1f));

            return FinalizeMesh(acc, "Mesh_FC26_SingleLEDCabinet");
        }

        /// <summary>
        /// Builds the complete stadium perimeter LED advertising ribbon & rear support structures around a FIFA pitch.
        /// </summary>
        public static Mesh BuildStadiumPerimeterMesh(
            float pitchWidth,
            float pitchLength,
            FC26AdBoardDimensions dims,
            FC26AdBoardPerimeterLayout layout,
            bool includeRearStruts = true)
        {
            var acc = new MeshAccum();

            BuildRingTier(acc, pitchWidth, pitchLength, dims, layout, includeRearStruts,
                extraOffset: 0f, yBase: 0f, heightScale: 1.0f, bannerPhaseOffsetMeters: 0f);

            if (layout == FC26AdBoardPerimeterLayout.DoubleRowPremierLeague)
            {
                // Elevated second-tier Premier League LED ribbon 1.75m behind & 0.34m elevated!
                BuildRingTier(acc, pitchWidth, pitchLength, dims, FC26AdBoardPerimeterLayout.Full360StadiumLoop,
                    includeRearStruts, extraOffset: 1.75f, yBase: 0.34f, heightScale: 0.82f, bannerPhaseOffsetMeters: dims.bannerRepeatLength * 0.5f);
            }

            return FinalizeMesh(acc, "Mesh_FC26_StadiumPerimeterAdBoards");
        }

        private static void BuildRingTier(
            MeshAccum acc,
            float pitchWidth,
            float pitchLength,
            FC26AdBoardDimensions baseDims,
            FC26AdBoardPerimeterLayout layout,
            bool includeRearStruts,
            float extraOffset,
            float yBase,
            float heightScale,
            float bannerPhaseOffsetMeters)
        {
            FC26AdBoardDimensions dims = baseDims;
            dims.boardHeight *= heightScale;

            float hx = pitchWidth * 0.5f + dims.touchlineOffsetFromLine + extraOffset;
            float hz = pitchLength * 0.5f + dims.goalLineOffsetFromLine + extraOffset;
            float bev = Mathf.Clamp(dims.cornerBevelLength, 0.4f, Mathf.Min(hx, hz) * 0.35f);

            // Clockwise loop around pitch when viewed from above, so Cross(inwardNormal, Up) ALWAYS points forward along the loop!
            // Wait - let's verify!
            // North side (Z = +hz): inwardNormal F = (0, 0, -1). Cross(F, Up) = (+1, 0, 0) -> West (-hx) to East (+hx)!
            // East side  (X = +hx): inwardNormal F = (-1, 0, 0). Cross(F, Up) = (0, 0, -1) -> North (+hz) to South (-hz)!
            // South side (Z = -hz): inwardNormal F = (0, 0, +1). Cross(F, Up) = (-1, 0, 0) -> East (+hx) to West (-hx)!
            // West side  (X = -hx): inwardNormal F = (+1, 0, 0). Cross(F, Up) = (0, 0, +1) -> South (-hz) to North (+hz)!
            Vector3 nwZ = new Vector3(-hx + bev, yBase, hz);
            Vector3 neZ = new Vector3( hx - bev, yBase, hz);
            Vector3 neX = new Vector3( hx, yBase,  hz - bev);
            Vector3 seX = new Vector3( hx, yBase, -hz + bev);
            Vector3 seZ = new Vector3( hx - bev, yBase, -hz);
            Vector3 swZ = new Vector3(-hx + bev, yBase, -hz);
            Vector3 swX = new Vector3(-hx, yBase, -hz + bev);
            Vector3 nwX = new Vector3(-hx, yBase,  hz - bev);

            var segments = new List<(Vector3 a, Vector3 b, Vector3 inwardN, bool struts)>(8)
            {
                // 1. West Touchline (South -> North, facing +X)
                (swX, nwX, Vector3.right, includeRearStruts),
                // 2. NW Beveled Corner
                (nwX, nwZ, new Vector3(1f, 0f, -1f).normalized, includeRearStruts),
                // 3. North Goal-Back Ribbon (West -> East, facing -Z)
                (nwZ, neZ, Vector3.back, includeRearStruts),
                // 4. NE Beveled Corner
                (neZ, neX, new Vector3(-1f, 0f, -1f).normalized, includeRearStruts),
                // 5. East Touchline (North -> South, facing -X)
                (neX, seX, Vector3.left, includeRearStruts),
            };

            if (layout != FC26AdBoardPerimeterLayout.ThreeSidedBroadcast_OpenSouth)
            {
                segments.Add((seX, seZ, new Vector3(-1f, 0f, 1f).normalized, includeRearStruts));
                segments.Add((seZ, swZ, Vector3.forward, includeRearStruts));
                segments.Add((swZ, swX, new Vector3(1f, 0f, 1f).normalized, includeRearStruts));
            }

            float totalLen = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                totalLen += Vector3.Distance(segments[i].a, segments[i].b);
            }
            totalLen = Mathf.Max(totalLen, 1f);

            float runningArc = bannerPhaseOffsetMeters;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                var prevSeg = segments[(i - 1 + segments.Count) % segments.Count];
                Vector3 jointOutward = -(prevSeg.inwardN + seg.inwardN);
                if (jointOutward.sqrMagnitude < 1e-4f) jointOutward = -seg.inwardN;
                jointOutward.Normalize();

                float segLen = Vector3.Distance(seg.a, seg.b);
                AppendStraightRun(acc, seg.a, seg.b, seg.inwardN, dims, seg.struts, runningArc, totalLen);
                AddCornerJunctionPost(acc, seg.a, jointOutward, dims.boardHeight, dims.backwardTiltDegrees);
                runningArc += segLen;
            }
            if (segments.Count > 0 && layout == FC26AdBoardPerimeterLayout.ThreeSidedBroadcast_OpenSouth)
            {
                var lastSeg = segments[segments.Count - 1];
                AddCornerJunctionPost(acc, lastSeg.b, -lastSeg.inwardN, dims.boardHeight, dims.backwardTiltDegrees);
            }
        }

        private static void AddCornerJunctionPost(
            MeshAccum acc,
            Vector3 basePos,
            Vector3 outwardDir,
            float boardHeight,
            float backwardTiltDegrees)
        {
            // Recessed & 7.5-deg tilted dark anodized junction column behind the LED corner (never protrudes in front!)
            const int sides = 8;
            const float radius = 0.054f;
            float tiltRad = backwardTiltDegrees * Mathf.Deg2Rad;
            Vector3 postUp = (Vector3.up * Mathf.Cos(tiltRad) + outwardDir * Mathf.Sin(tiltRad)).normalized;
            Vector3 postOrigin = basePos + outwardDir * 0.096f;
            float postH = boardHeight - 0.018f;
            Vector2 z2 = Vector2.zero;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(-a0) * radius, 0f, Mathf.Sin(-a0) * radius);
                Vector3 d1 = new Vector3(Mathf.Cos(-a1) * radius, 0f, Mathf.Sin(-a1) * radius);

                acc.AddQuad(
                    postOrigin + d0,
                    postOrigin + d1,
                    postOrigin + d1 + postUp * postH,
                    postOrigin + d0 + postUp * postH,
                    new Vector2(i / (float)sides, 0f),
                    new Vector2((i + 1) / (float)sides, 0f),
                    new Vector2((i + 1) / (float)sides, 1f),
                    new Vector2(i / (float)sides, 1f),
                    z2, z2, z2, z2, ColChassis, isLEDScreen: false);

                acc.AddQuad(
                    postOrigin + postUp * postH,
                    postOrigin + d1 + postUp * postH,
                    postOrigin + d0 + postUp * postH,
                    postOrigin + postUp * postH,
                    z2, z2, z2, z2, z2, z2, z2, z2, ColTopCushion, isLEDScreen: false);
            }
        }

        private static void AppendStraightRun(
            MeshAccum acc,
            Vector3 startPos,
            Vector3 endPos,
            Vector3 inwardPitchNormal,
            FC26AdBoardDimensions dims,
            bool includeRearStruts,
            float startArcMeters,
            float totalPerimeterMeters)
        {
            Vector3 delta = endPos - startPos;
            float runLen = delta.magnitude;
            if (runLen < 0.08f) return;

            Vector3 axisR = delta / runLen; // Along ribbon left-to-right when viewed from pitch
            Vector3 axisWorldUp = Vector3.up;
            // Ensure inward normal is orthogonal to axisR in horizontal plane
            Vector3 horizFront = Vector3.Cross(axisR, axisWorldUp).normalized;
            if (Vector3.Dot(horizFront, inwardPitchNormal) < 0f) horizFront = -horizFront;
            Vector3 horizBack = -horizFront;

            float tiltRad = dims.backwardTiltDegrees * Mathf.Deg2Rad;
            float cosT = Mathf.Cos(tiltRad);
            float sinT = Mathf.Sin(tiltRad);

            // Tilted cabinet coordinate axes:
            // panelUp tilts backward (+horizBack) as Y increases; panelFront tilts slightly upward (+Y)!
            Vector3 panelUp = (axisWorldUp * cosT + horizBack * sinT).normalized;
            Vector3 panelFront = (horizFront * cosT + axisWorldUp * sinT).normalized;
            Vector3 panelBack = -panelFront;

            int moduleCount = Mathf.Max(1, Mathf.RoundToInt(runLen / Mathf.Max(0.5f, dims.cabinetModuleLength)));
            float modLen = runLen / moduleCount;
            float repeatLen = Mathf.Max(1.0f, dims.bannerRepeatLength);

            float H = dims.boardHeight;
            float plinthH = 0.052f;
            float topCushionR = 0.046f;
            float screenBot = plinthH;
            float screenTop = Mathf.Max(screenBot + 0.25f, H - topCushionR * 1.65f);
            float screenSpan = screenTop - screenBot;
            float chassisDepth = 0.125f;
            float screenRecess = 0.022f;
            float visorOverhang = 0.032f;
            float visorH = 0.022f;

            Vector3 runMid = (startPos + endPos) * 0.5f;
            float uStart = startArcMeters / repeatLen;
            float uEnd = (startArcMeters + runLen) / repeatLen;
            float perimStart = Mathf.Repeat(startArcMeters / totalPerimeterMeters, 1f);
            float perimEnd = perimStart + runLen / totalPerimeterMeters;

            // =================================================================
            // 1. Submesh 0: Continuous Seamless Full-Run Active LED Ribbon
            //    ZERO vertical black dividers or dense wireframe boxes!
            // =================================================================
            Vector3 sOffset = panelBack * screenRecess;
            Vector3 sBL = startPos + panelUp * screenBot + sOffset;
            Vector3 sBR = endPos   + panelUp * screenBot + sOffset;
            Vector3 sTR = endPos   + panelUp * screenTop + sOffset;
            Vector3 sTL = startPos + panelUp * screenTop + sOffset;

            acc.AddQuad(
                sBL, sBR, sTR, sTL,
                new Vector2(uStart, 0f), new Vector2(uEnd, 0f), new Vector2(uEnd, 1f), new Vector2(uStart, 1f),
                new Vector2(0f, perimStart), new Vector2(1f, perimEnd), new Vector2(1f, perimEnd), new Vector2(0f, perimStart),
                Color.white, isLEDScreen: true);

            // =================================================================
            // 2. Submesh 1: Continuous Plinth, Rear Chassis & Sun/Rain Visor
            //    Rear chassis starts 1.8cm BEHIND screenRecess (zero Z-fighting!)
            // =================================================================
            Vector3 plCenter = runMid + panelUp * (plinthH * 0.5f) + panelBack * (chassisDepth * 0.5f);
            acc.AddOrientedBox(plCenter, axisR, panelUp, panelBack,
                new Vector3(runLen * 0.5f, plinthH * 0.5f, chassisDepth * 0.5f), ColChassis, 0.25f);

            float chassisFrontStart = screenRecess + 0.018f;
            float backBodyDepth = Mathf.Max(0.04f, chassisDepth - chassisFrontStart);
            Vector3 bodyCenter = runMid + panelUp * (screenBot + screenSpan * 0.5f)
                               + panelBack * (chassisFrontStart + backBodyDepth * 0.5f);
            acc.AddOrientedBox(bodyCenter, axisR, panelUp, panelBack,
                new Vector3(runLen * 0.5f, screenSpan * 0.5f, backBodyDepth * 0.5f), ColChassis, 0.25f);

            float visorTotalDepth = chassisDepth + visorOverhang;
            Vector3 visorCenter = runMid + panelUp * (screenTop + visorH * 0.5f)
                                + panelBack * ((chassisDepth - visorOverhang) * 0.5f);
            acc.AddOrientedBox(visorCenter, axisR, panelUp, panelBack,
                new Vector3(runLen * 0.5f, visorH * 0.5f, visorTotalDepth * 0.5f), ColChassis, 0.25f);

            // =================================================================
            // 3. Continuous Rounded 6-Facet Top Anti-Collision Safety Cushion
            // =================================================================
            Vector3 padAxisStart = startPos + panelUp * (screenTop + visorH - 0.004f) + panelBack * (chassisDepth * 0.42f);
            Vector3 padAxisEnd   = endPos   + panelUp * (screenTop + visorH - 0.004f) + panelBack * (chassisDepth * 0.42f);
            float padRadiusZ = chassisDepth * 0.58f;
            float padRadiusY = topCushionR;

            const int arcSteps = 6;
            for (int s = 0; s < arcSteps; s++)
            {
                float a0 = Mathf.PI * (1f - s / (float)arcSteps);
                float a1 = Mathf.PI * (1f - (s + 1) / (float)arcSteps);

                Vector3 off0 = panelBack * (Mathf.Cos(a0) * padRadiusZ) + panelUp * (Mathf.Sin(a0) * padRadiusY);
                Vector3 off1 = panelBack * (Mathf.Cos(a1) * padRadiusZ) + panelUp * (Mathf.Sin(a1) * padRadiusY);

                Color facetCol = (s == 1) ? ColSafetyStripe : ColTopCushion;
                Vector2 z2 = Vector2.zero;
                acc.AddQuad(
                    padAxisStart + off0,
                    padAxisEnd   + off0,
                    padAxisEnd   + off1,
                    padAxisStart + off1,
                    new Vector2(0f, s / (float)arcSteps),
                    new Vector2(runLen * 0.25f, s / (float)arcSteps),
                    new Vector2(runLen * 0.25f, (s + 1) / (float)arcSteps),
                    new Vector2(0f, (s + 1) / (float)arcSteps),
                    z2, z2, z2, z2, facetCol, isLEDScreen: false);
            }

            // =================================================================
            // 4. Rear Galvanized Steel A-Frame Support Legs & Power Boxes
            //    Placed strictly on the BACK side (+panelBack) every ~2.6m!
            // =================================================================
            if (includeRearStruts)
            {
                Vector3 conduitCenter = runMid + panelUp * (H * 0.44f) + panelBack * (chassisDepth + 0.020f);
                acc.AddOrientedBox(conduitCenter, axisR, panelUp, panelBack,
                    new Vector3(runLen * 0.5f, 0.016f, 0.016f), ColTopCushion);

                float strutSpacing = Mathf.Max(1.2f, dims.cabinetModuleLength);
                int strutCount = Mathf.Max(1, Mathf.RoundToInt(runLen / strutSpacing));
                float actualStep = runLen / strutCount;

                for (int m = 0; m < strutCount; m++)
                {
                    Vector3 pMid = startPos + axisR * ((m + 0.5f) * actualStep);
                    float strutBackReach = 0.58f;

                    Vector3 baseRailCenter = pMid + axisWorldUp * 0.020f + horizBack * (chassisDepth + strutBackReach * 0.48f);
                    acc.AddOrientedBox(baseRailCenter, axisR, axisWorldUp, horizBack,
                        new Vector3(0.026f, 0.020f, strutBackReach * 0.52f), ColSteelStrut);

                    Vector3 footCenter = pMid + axisWorldUp * 0.024f + horizBack * (chassisDepth + strutBackReach * 0.90f);
                    acc.AddOrientedBox(footCenter, axisR, axisWorldUp, horizBack,
                        new Vector3(0.065f, 0.024f, 0.085f), ColTopCushion);

                    Vector3 strutTop = pMid + panelUp * (H * 0.78f) + panelBack * (chassisDepth + 0.01f);
                    Vector3 strutBot = pMid + axisWorldUp * 0.035f + horizBack * (chassisDepth + strutBackReach * 0.86f);
                    Vector3 strutVec = strutBot - strutTop;
                    float strutLen = strutVec.magnitude;
                    if (strutLen > 0.1f)
                    {
                        Vector3 strutDir = strutVec / strutLen;
                        Vector3 strutOrtho = Vector3.Cross(axisR, strutDir).normalized;
                        acc.AddOrientedBox((strutTop + strutBot) * 0.5f, axisR, strutDir, strutOrtho,
                            new Vector3(0.022f, strutLen * 0.5f, 0.022f), ColSteelStrut);
                    }

                    Vector3 tieA = pMid + panelUp * (H * 0.36f) + panelBack * chassisDepth;
                    Vector3 tieB = Vector3.Lerp(strutTop, strutBot, 0.56f);
                    Vector3 tieDiff = tieB - tieA;
                    float tieLen = tieDiff.magnitude;
                    if (tieLen > 0.05f)
                    {
                        Vector3 tieDir = tieDiff / tieLen;
                        Vector3 tieUp = Vector3.Cross(tieDir, axisR).normalized;
                        acc.AddOrientedBox((tieA + tieB) * 0.5f, axisR, tieUp, tieDir,
                            new Vector3(0.018f, 0.016f, tieLen * 0.5f), ColSteelStrut);
                    }

                    Vector3 boxCenter = pMid + axisR * (actualStep * 0.22f) + panelUp * (H * 0.46f) + panelBack * (chassisDepth + 0.036f);
                    acc.AddOrientedBox(boxCenter, axisR, panelUp, panelBack,
                        new Vector3(0.11f, 0.14f, 0.036f), ColSteelStrut);
                }
            }
        }

        private static Mesh FinalizeMesh(MeshAccum acc, string meshName)
        {
            var mesh = new Mesh { name = meshName };
            if (acc.verts.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(acc.verts);
            mesh.SetNormals(acc.norms);
            mesh.SetTangents(acc.tangs);
            mesh.SetUVs(0, acc.uvs0);
            mesh.SetUVs(1, acc.uvs1);
            mesh.SetColors(acc.cols);

            mesh.subMeshCount = 2;
            mesh.SetTriangles(acc.trisLED, 0);
            mesh.SetTriangles(acc.trisHW, 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
