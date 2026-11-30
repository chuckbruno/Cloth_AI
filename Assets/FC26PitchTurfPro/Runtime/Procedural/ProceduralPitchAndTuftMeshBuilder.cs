using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FC26PitchTurfPro
{
    /// <summary>
    /// Generates:
    /// 1) Regulation FIFA 11v11 subdivided planar pitch mesh with world-aligned tangents.
    /// 2) Authentic mowed stadium ryegrass tuft mesh (reel-mower clipped tips, curved profile,
    ///    clean [0..1] per-blade UVs compatible with custom blade textures).
    /// </summary>
    public static class ProceduralPitchAndTuftMeshBuilder
    {
        public static Mesh BuildStadiumPitchMesh(
            float totalWidth,
            float totalLength,
            int subdivisionsX = 48,
            int subdivisionsZ = 68)
        {
            subdivisionsX = Mathf.Clamp(subdivisionsX, 4, 200);
            subdivisionsZ = Mathf.Clamp(subdivisionsZ, 4, 250);

            int vertsX = subdivisionsX + 1;
            int vertsZ = subdivisionsZ + 1;
            int vertCount = vertsX * vertsZ;

            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var tangents = new Vector4[vertCount];
            var uvs = new Vector2[vertCount];
            var triangles = new int[subdivisionsX * subdivisionsZ * 6];

            float halfW = totalWidth * 0.5f;
            float halfL = totalLength * 0.5f;

            int vIdx = 0;
            for (int z = 0; z < vertsZ; z++)
            {
                float tz = (float)z / subdivisionsZ;
                float posZ = Mathf.Lerp(-halfL, halfL, tz);
                for (int x = 0; x < vertsX; x++)
                {
                    float tx = (float)x / subdivisionsX;
                    float posX = Mathf.Lerp(-halfW, halfW, tx);

                    vertices[vIdx] = new Vector3(posX, 0f, posZ);
                    normals[vIdx] = Vector3.up;
                    tangents[vIdx] = new Vector4(1f, 0f, 0f, 1f);
                    uvs[vIdx] = new Vector2(tx, tz);
                    vIdx++;
                }
            }

            int tIdx = 0;
            for (int z = 0; z < subdivisionsZ; z++)
            {
                int rowStart = z * vertsX;
                int nextRowStart = (z + 1) * vertsX;
                for (int x = 0; x < subdivisionsX; x++)
                {
                    int i0 = rowStart + x;
                    int i1 = rowStart + x + 1;
                    int i2 = nextRowStart + x;
                    int i3 = nextRowStart + x + 1;

                    triangles[tIdx++] = i0;
                    triangles[tIdx++] = i2;
                    triangles[tIdx++] = i1;

                    triangles[tIdx++] = i1;
                    triangles[tIdx++] = i2;
                    triangles[tIdx++] = i3;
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
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a normalized height=1.0 multi-blade mowed stadium grass tuft.
        /// Because stadium ryegrass is cut by precision reel mowers (~28mm-36mm), blades taper
        /// to a clipped ~42% width flat top rather than a wild needle point!
        /// </summary>
        public static Mesh BuildGrassTuftMesh(int bladesPerTuft = 3, int segmentsPerBlade = 3, float aspectWidthToHeight = 0.16f)
        {
            bladesPerTuft = Mathf.Clamp(bladesPerTuft, 1, 6);
            segmentsPerBlade = Mathf.Clamp(segmentsPerBlade, 2, 5);

            var vertices = new List<Vector3>(bladesPerTuft * (segmentsPerBlade + 1) * 2);
            var normals = new List<Vector3>(bladesPerTuft * (segmentsPerBlade + 1) * 2);
            var uvs = new List<Vector2>(bladesPerTuft * (segmentsPerBlade + 1) * 2);
            var colors = new List<Color>(bladesPerTuft * (segmentsPerBlade + 1) * 2);
            var triangles = new List<int>(bladesPerTuft * segmentsPerBlade * 6);

            float goldenAngle = 2.39996323f; // Natural botanical phyllotaxis fan
            for (int b = 0; b < bladesPerTuft; b++)
            {
                float bladeId01 = bladesPerTuft > 1 ? (float)b / (bladesPerTuft - 1) : 0.5f;
                float yaw = b * goldenAngle + 0.35f;
                float cosY = Mathf.Cos(yaw);
                float sinY = Mathf.Sin(yaw);

                Vector3 rightDir = new Vector3(cosY, 0f, -sinY);
                Vector3 forwardDir = new Vector3(sinY, 0f, cosY);

                // Slight clump root offset so blades emerge as a realistic turf crown
                float rootOffsetDist = bladesPerTuft > 1 ? 0.14f : 0f;
                Vector3 rootOffset = forwardDir * rootOffsetDist;

                float bladeHeightScale = Mathf.Lerp(0.86f, 1.0f, ((b * 37) % 10) / 9f);
                float outwardArch = Mathf.Lerp(0.16f, 0.32f, bladeId01);
                float halfBaseWidth = aspectWidthToHeight * 0.5f;

                int baseVert = vertices.Count;
                for (int s = 0; s <= segmentsPerBlade; s++)
                {
                    float t = (float)s / segmentsPerBlade;
                    // Reel-mower clipped ryegrass taper: 1.0 at root -> 0.42 clipped tip
                    float widthFactor = Mathf.Lerp(1.0f, 0.42f, t * t * 0.65f + t * 0.35f);
                    float y = t * bladeHeightScale;
                    float archForward = outwardArch * (t * t);

                    Vector3 spinePos = rootOffset + forwardDir * archForward + new Vector3(0f, y, 0f);
                    Vector3 vLeft = spinePos - rightDir * (halfBaseWidth * widthFactor);
                    Vector3 vRight = spinePos + rightDir * (halfBaseWidth * widthFactor);

                    // Subtle V-fold normal across blade width so light catches both edges naturally
                    Vector3 faceUpNormal = (Vector3.up * 0.72f - forwardDir * (outwardArch * 1.3f * t)).normalized;
                    Vector3 nLeft = (faceUpNormal - rightDir * 0.28f).normalized;
                    Vector3 nRight = (faceUpNormal + rightDir * 0.28f).normalized;

                    vertices.Add(vLeft);
                    vertices.Add(vRight);
                    normals.Add(nLeft);
                    normals.Add(nRight);
                    uvs.Add(new Vector2(0f, t));
                    uvs.Add(new Vector2(1f, t));

                    Color c = new Color(bladeId01, t, 0f, 1f);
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
                name = $"Mesh_FC26_GrassTuft_{bladesPerTuft}Blades"
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
