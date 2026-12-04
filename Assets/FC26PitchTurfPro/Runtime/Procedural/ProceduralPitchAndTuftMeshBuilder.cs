using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FC26PitchTurfPro
{
    /// <summary>
    /// Generates:
    /// 1) Regulation FIFA 11v11 subdivided planar pitch mesh with world-aligned tangents.
    /// 2) Scattered Micro-Sod Turf Patch mesh (8-14 curved mowed ryegrass blades distributed
    ///    uniformly across a [-0.55..+0.55] normalized cell via UV1 so every GPU instance
    ///    carpets its entire grid cell without clumping gaps!).
    /// </summary>
    public static class ProceduralPitchAndTuftMeshBuilder
    {
        public static Mesh BuildStadiumPitchMesh(
            float totalWidth,
            float totalLength,
            int subdivisionsX = 52,
            int subdivisionsZ = 76,
            float innerTurfWidth = 0f,
            float innerTurfLength = 0f)
        {
            subdivisionsX = Mathf.Clamp(subdivisionsX, 4, 200);
            subdivisionsZ = Mathf.Clamp(subdivisionsZ, 4, 250);

            float halfW = totalWidth * 0.5f;
            float halfL = totalLength * 0.5f;

            bool splitSurround = innerTurfWidth > 0.01f && innerTurfLength > 0.01f
                && (innerTurfWidth < totalWidth - 0.01f || innerTurfLength < totalLength - 0.01f);
            float halfInnerW = Mathf.Min(innerTurfWidth * 0.5f, halfW);
            float halfInnerL = Mathf.Min(innerTurfLength * 0.5f, halfL);

            float[] xs = BuildAxisCoords(-halfW, halfW, subdivisionsX, splitSurround, halfInnerW);
            float[] zs = BuildAxisCoords(-halfL, halfL, subdivisionsZ, splitSurround, halfInnerL);

            int vertsX = xs.Length;
            int vertsZ = zs.Length;
            int cellsX = vertsX - 1;
            int cellsZ = vertsZ - 1;
            int vertCount = vertsX * vertsZ;

            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var tangents = new Vector4[vertCount];
            var uvs = new Vector2[vertCount];

            int vIdx = 0;
            for (int z = 0; z < vertsZ; z++)
            {
                float posZ = zs[z];
                float tz = Mathf.InverseLerp(-halfL, halfL, posZ);
                for (int x = 0; x < vertsX; x++)
                {
                    float posX = xs[x];
                    float tx = Mathf.InverseLerp(-halfW, halfW, posX);

                    vertices[vIdx] = new Vector3(posX, 0f, posZ);
                    normals[vIdx] = Vector3.up;
                    tangents[vIdx] = new Vector4(1f, 0f, 0f, 1f);
                    uvs[vIdx] = new Vector2(tx, tz);
                    vIdx++;
                }
            }

            var innerTriangles = new List<int>(cellsX * cellsZ * 6);
            var outerTriangles = splitSurround ? new List<int>(cellsX * cellsZ * 2) : null;

            for (int z = 0; z < cellsZ; z++)
            {
                int rowStart = z * vertsX;
                int nextRowStart = (z + 1) * vertsX;
                float midZ = 0.5f * (zs[z] + zs[z + 1]);
                for (int x = 0; x < cellsX; x++)
                {
                    int i0 = rowStart + x;
                    int i1 = rowStart + x + 1;
                    int i2 = nextRowStart + x;
                    int i3 = nextRowStart + x + 1;

                    float midX = 0.5f * (xs[x] + xs[x + 1]);
                    bool isOuter = splitSurround && (Mathf.Abs(midX) > halfInnerW || Mathf.Abs(midZ) > halfInnerL);
                    List<int> target = isOuter ? outerTriangles : innerTriangles;

                    target.Add(i0);
                    target.Add(i2);
                    target.Add(i1);

                    target.Add(i1);
                    target.Add(i2);
                    target.Add(i3);
                }
            }

            var mesh = new Mesh
            {
                name = "Mesh_FC26_StadiumPitchGround",
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;

            if (splitSurround && outerTriangles.Count > 0)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(innerTriangles, 0);
                mesh.SetTriangles(outerTriangles, 1);
            }
            else
            {
                mesh.triangles = innerTriangles.ToArray();
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        private static float[] BuildAxisCoords(float minVal, float maxVal, int subdivisions, bool insertInnerCut, float halfInner)
        {
            var coords = new List<float>(subdivisions + 3);
            for (int i = 0; i <= subdivisions; i++)
            {
                coords.Add(Mathf.Lerp(minVal, maxVal, (float)i / subdivisions));
            }
            if (insertInnerCut && halfInner > 0.01f && halfInner < maxVal - 0.01f)
            {
                InsertUniqueSorted(coords, -halfInner);
                InsertUniqueSorted(coords, halfInner);
            }
            coords.Sort();
            return coords.ToArray();
        }

        private static void InsertUniqueSorted(List<float> list, float value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (Mathf.Abs(list[i] - value) < 0.02f)
                {
                    list[i] = value;
                    return;
                }
            }
            list.Add(value);
        }

        /// <summary>
        /// Builds a normalized height=1.0 Micro-Sod Patch containing multiple mowed stadium grass blades.
        /// - positionOS.xyz : single-blade local geometry centered at (0,0,0), height [0..1]
        /// - uv0 (TEXCOORD0): [0..1] x [0..1] per-blade texture UV (compatible with custom grass blade textures)
        /// - uv1 (TEXCOORD1): xy = normalized cell scatter offset in [-0.54, +0.54] (scaled by _RingCellSpacing in VS!),
        ///                    z  = per-blade random hash [0..1], w = per-blade height scale [0.78..1.12]
        /// </summary>
        public static Mesh BuildGrassTuftMesh(int bladesPerPatch = 14, int segmentsPerBlade = 2, float aspectWidthToHeight = 0.155f)
        {
            bladesPerPatch = Mathf.Clamp(bladesPerPatch, 3, 22);
            segmentsPerBlade = Mathf.Clamp(segmentsPerBlade, 2, 4);

            int vertsPerBlade = (segmentsPerBlade + 1) * 2;
            var vertices = new List<Vector3>(bladesPerPatch * vertsPerBlade);
            var normals = new List<Vector3>(bladesPerPatch * vertsPerBlade);
            var uvs0 = new List<Vector2>(bladesPerPatch * vertsPerBlade);
            var uvs1 = new List<Vector4>(bladesPerPatch * vertsPerBlade);
            var colors = new List<Color>(bladesPerPatch * vertsPerBlade);
            var triangles = new List<int>(bladesPerPatch * segmentsPerBlade * 6);

            // Low-discrepancy R2 quasi-random sequence distributes blades evenly across the entire square cell
            // with slight overlap (+/- 0.54) so neighboring cells knit together with ZERO bare seams!
            const float g = 1.3247179572f;
            const float a1 = 1.0f / g;
            const float a2 = 1.0f / (g * g);

            for (int b = 0; b < bladesPerPatch; b++)
            {
                float u = ((0.5f + a1 * (b + 1)) % 1.0f) - 0.5f;
                float v = ((0.5f + a2 * (b + 1)) % 1.0f) - 0.5f;
                Vector2 cellScatter = new Vector2(u * 1.08f, v * 1.08f);

                float bladeHash = ((b * 0.6180339887f) + 0.17f) % 1.0f;
                float yaw = bladeHash * Mathf.PI * 2.0f + b * 2.39996323f;
                float cosY = Mathf.Cos(yaw);
                float sinY = Mathf.Sin(yaw);

                Vector3 rightDir = new Vector3(cosY, 0f, -sinY);
                Vector3 forwardDir = new Vector3(sinY, 0f, cosY);

                float bladeHeightVar = Mathf.Lerp(0.84f, 1.10f, ((b * 29 + 7) % 13) / 12f);
                // Upright, perky stadium ryegrass: only gentle 5% - 12% natural botanical curve!
                float outwardArch = Mathf.Lerp(0.05f, 0.12f, bladeHash);
                float halfBaseWidth = aspectWidthToHeight * 0.5f * Mathf.Lerp(0.90f, 1.12f, bladeHash);

                int baseVert = vertices.Count;
                for (int s = 0; s <= segmentsPerBlade; s++)
                {
                    float t = (float)s / segmentsPerBlade;
                    // Fuller mowed stadium ryegrass blade: clearly visible tactile leaf tapering to ~38% cut tip
                    float widthFactor = Mathf.Lerp(1.0f, 0.38f, t * t * 0.65f + t * 0.35f);
                    float y = t;
                    float archForward = outwardArch * (t * t);

                    Vector3 spinePos = forwardDir * archForward + new Vector3(0f, y, 0f);
                    Vector3 vLeft = spinePos - rightDir * (halfBaseWidth * widthFactor);
                    Vector3 vRight = spinePos + rightDir * (halfBaseWidth * widthFactor);

                    Vector3 faceUpNormal = (Vector3.up * 0.70f - forwardDir * (outwardArch * 1.25f * t)).normalized;
                    Vector3 nLeft = (faceUpNormal - rightDir * 0.30f).normalized;
                    Vector3 nRight = (faceUpNormal + rightDir * 0.30f).normalized;

                    vertices.Add(vLeft);
                    vertices.Add(vRight);
                    normals.Add(nLeft);
                    normals.Add(nRight);
                    uvs0.Add(new Vector2(0f, t));
                    uvs0.Add(new Vector2(1f, t));

                    Vector4 scatterData = new Vector4(cellScatter.x, cellScatter.y, bladeHash, bladeHeightVar);
                    uvs1.Add(scatterData);
                    uvs1.Add(scatterData);

                    Color c = new Color(bladeHash, t, 0f, 1f);
                    colors.Add(c);
                    colors.Add(c);
                }

                for (int s = 0; s < segmentsPerBlade; s++)
                {
                    int r0 = baseVert + s * 2;
                    int r1 = r0 + 1;
                    int r2 = r0 + 2;
                    int r3 = r0 + 3;

                    triangles.Add(r0);
                    triangles.Add(r2);
                    triangles.Add(r1);

                    triangles.Add(r1);
                    triangles.Add(r2);
                    triangles.Add(r3);
                }
            }

            var mesh = new Mesh
            {
                name = $"Mesh_FC26_MicroSodPatch_{bladesPerPatch}Blades"
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs0);
            mesh.SetUVs(1, uvs1);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1.0f, 1.2f));
            return mesh;
        }
    }
}
