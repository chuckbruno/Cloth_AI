using System.Collections.Generic;
using UnityEngine;

namespace GoalNetPhysicsPro
{
    /// <summary>
    /// 100% Procedural normalized cube-sphere generator for FIFA Size-5 match soccer balls (zero external FBX dependency).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ProceduralSoccerBallGenerator : MonoBehaviour
    {
        [Tooltip("Regulation Size-5 soccer ball radius in meters (default 0.11m).")]
        [Range(0.08f, 0.25f)]
        public float radius = 0.11f;

        [Tooltip("Subdivision resolution per cube face (16 produces a silky-smooth 1,536-quad sphere).")]
        [Range(8, 28)]
        public int subdivisions = 16;

        [SerializeField, HideInInspector]
        private Mesh generatedBallMesh;

        public Mesh GeneratedMesh => generatedBallMesh;

        public void AssignSavedMeshAsset(Mesh savedMesh)
        {
            if (savedMesh == null) return;
            generatedBallMesh = savedMesh;
            var mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = savedMesh;
            var sc = GetComponent<SphereCollider>();
            if (sc != null) sc.radius = radius;
        }

        private void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null)
            {
                RebuildBallMesh();
            }
        }

        [ContextMenu("Rebuild Procedural Soccer Ball Mesh")]
        public void RebuildBallMesh()
        {
            generatedBallMesh = CreateSpherifiedCubeMesh(radius, subdivisions);
            var mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = generatedBallMesh;

            var sc = GetComponent<SphereCollider>();
            if (sc != null) sc.radius = radius;
        }

        public static Mesh CreateSpherifiedCubeMesh(float r, int res)
        {
            res = Mathf.Clamp(res, 6, 32);
            Vector3[] faceNormals =
            {
                Vector3.up, Vector3.down,
                Vector3.left, Vector3.right,
                Vector3.forward, Vector3.back
            };

            var verts = new List<Vector3>(6 * (res + 1) * (res + 1));
            var norms = new List<Vector3>(6 * (res + 1) * (res + 1));
            var uvs = new List<Vector2>(6 * (res + 1) * (res + 1));
            var tris = new List<int>(6 * res * res * 6);

            foreach (Vector3 localUp in faceNormals)
            {
                Vector3 axisA = new Vector3(localUp.y, localUp.z, localUp.x);
                Vector3 axisB = Vector3.Cross(localUp, axisA);
                int baseIdx = verts.Count;

                for (int y = 0; y <= res; y++)
                {
                    for (int x = 0; x <= res; x++)
                    {
                        Vector2 pct = new Vector2((float)x / res, (float)y / res);
                        Vector3 pCube = localUp + (pct.x - 0.5f) * 2f * axisA + (pct.y - 0.5f) * 2f * axisB;

                        // Spherify with uniform angular spacing (reduces cube-corner distortion)
                        float x2 = pCube.x * pCube.x;
                        float y2 = pCube.y * pCube.y;
                        float z2 = pCube.z * pCube.z;
                        Vector3 unit = new Vector3(
                            pCube.x * Mathf.Sqrt(Mathf.Max(0f, 1f - y2 * 0.5f - z2 * 0.5f + y2 * z2 / 3f)),
                            pCube.y * Mathf.Sqrt(Mathf.Max(0f, 1f - z2 * 0.5f - x2 * 0.5f + z2 * x2 / 3f)),
                            pCube.z * Mathf.Sqrt(Mathf.Max(0f, 1f - x2 * 0.5f - y2 * 0.5f + x2 * y2 / 3f))).normalized;

                        verts.Add(unit * r);
                        norms.Add(unit);
                        uvs.Add(pct);
                    }
                }

                int stride = res + 1;
                for (int y = 0; y < res; y++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        int i00 = baseIdx + y * stride + x;
                        int i10 = i00 + 1;
                        int i01 = i00 + stride;
                        int i11 = i01 + 1;

                        tris.Add(i00); tris.Add(i11); tris.Add(i01);
                        tris.Add(i00); tris.Add(i10); tris.Add(i11);
                    }
                }
            }

            var mesh = new Mesh
            {
                name = $"SoccerBall_Procedural_R{r:F2}"
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
