using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetPhysicsPro
{
    public enum GoalSizePreset
    {
        FIFA_11v11 = 0,
        Youth_7v7 = 1,
        Futsal_5v5 = 2,
        Custom = 3
    }

    public enum RearSupportStyle
    {
        StadiumStanchionCable = 0,
        FullBoxFrame = 1
    }

    /// <summary>
    /// 100% Procedural zero-copyright-risk Goal Frame + 4-Panel Welded Goal Net Mesh Generator.
    /// Generates watertight Top, Back, Left, and Right net panels with exact UV cord mapping and black/white pin vertex colors.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ProceduralGoalNetGenerator : MonoBehaviour
    {
        public const string FrameRootName = "GoalFrame_Procedural";

        [Header("Goal Size Preset & Dimensions")]
        [Tooltip("Select standard FIFA 11v11 (7.32x2.44m), Youth 7v7 (5.0x2.0m), Futsal 5v5 (3.0x2.0m), or Custom.")]
        public GoalSizePreset sizePreset = GoalSizePreset.FIFA_11v11;

        [Tooltip("Inner width between left and right goalposts (meters). FIFA 11v11 = 7.32m.")]
        [Range(1.5f, 10.0f)]
        public float goalWidth = 7.32f;

        [Tooltip("Height from ground to crossbar center (meters). FIFA 11v11 = 2.44m.")]
        [Range(1.0f, 4.0f)]
        public float goalHeight = 2.44f;

        [Tooltip("Top roof net depth from crossbar to top-rear support (meters).")]
        [Range(0.4f, 3.5f)]
        public float topDepth = 1.15f;

        [Tooltip("Bottom ground base depth from goal line to rear ground bar (meters).")]
        [Range(0.6f, 4.0f)]
        public float bottomDepth = 2.25f;

        [Tooltip("Simulation mesh quad spacing (meters). Smaller = finer cloth resolution; 0.12-0.15m gives ~1,900-2,400 welded particles.")]
        [Range(0.08f, 0.25f)]
        public float meshCellSize = 0.135f;

        [Tooltip("Radius of front goalposts and crossbar (meters).")]
        [Range(0.03f, 0.10f)]
        public float postRadius = 0.060f;

        [Header("Pinning & Rear Stanchion Style")]
        [Tooltip("StadiumStanchionCable pins top-rear corners to outer stanchion poles (classic FC26 wave!); FullBoxFrame pins entire top-rear bar.")]
        public RearSupportStyle rearSupportStyle = RearSupportStyle.StadiumStanchionCable;

        [Tooltip("If true, pins the bottom net skirt along the left, right, and rear ground bars.")]
        public bool pinBottomGroundBars = true;

        [Header("Visual Cord Density")]
        [Tooltip("Visual net square cells per meter in the procedural cutout shader.")]
        [Range(4.0f, 16.0f)]
        public float visualSquaresPerMeter = 9.0f;

        [SerializeField, HideInInspector]
        private Mesh generatedNetMesh;

        public Mesh GeneratedMesh => generatedNetMesh;
        public float HalfWidth => goalWidth * 0.5f;

        public void AssignSavedMeshAsset(Mesh savedMesh)
        {
            if (savedMesh == null) return;
            generatedNetMesh = savedMesh;
            var mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = savedMesh;
            var sim = GetComponent<GoalNetSimulation>();
            if (sim != null) sim.SetSourceMeshAndReinitialize(savedMesh);
        }

        private void Awake()
        {
            if (GetComponent<MeshFilter>().sharedMesh == null)
            {
                RebuildGoalAndNet();
            }
            else
            {
                EnsureFrameBuilt();
            }
        }

        public void ApplySizePresetValues(GoalSizePreset preset)
        {
            sizePreset = preset;
            switch (preset)
            {
                case GoalSizePreset.FIFA_11v11:
                    goalWidth = 7.32f;
                    goalHeight = 2.44f;
                    topDepth = 1.15f;
                    bottomDepth = 2.25f;
                    meshCellSize = 0.135f;
                    postRadius = 0.060f;
                    break;
                case GoalSizePreset.Youth_7v7:
                    goalWidth = 5.00f;
                    goalHeight = 2.00f;
                    topDepth = 0.85f;
                    bottomDepth = 1.65f;
                    meshCellSize = 0.115f;
                    postRadius = 0.052f;
                    break;
                case GoalSizePreset.Futsal_5v5:
                    goalWidth = 3.00f;
                    goalHeight = 2.00f;
                    topDepth = 0.80f;
                    bottomDepth = 1.10f;
                    meshCellSize = 0.095f;
                    postRadius = 0.045f;
                    break;
            }
        }

        [ContextMenu("Rebuild Procedural Goal & Net")]
        public void RebuildGoalAndNet()
        {
            if (sizePreset != GoalSizePreset.Custom)
            {
                ApplySizePresetValues(sizePreset);
            }

            generatedNetMesh = BuildFourPanelNetMesh();
            var mf = GetComponent<MeshFilter>();
            if (mf != null)
            {
                mf.sharedMesh = generatedNetMesh;
            }

            RebuildGoalFrameGeometry();

            var vis = GetComponent<GoalNetVisualController>();
            if (vis != null) vis.ApplyMaterial();

            var sim = GetComponent<GoalNetSimulation>();
            if (sim != null)
            {
                sim.SetSourceMeshAndReinitialize(generatedNetMesh);
            }
        }

        public void EnsureFrameBuilt()
        {
            Transform existing = transform.Find(FrameRootName);
            if (existing == null || existing.childCount < 5)
            {
                RebuildGoalFrameGeometry();
            }
        }

        public Mesh BuildFourPanelNetMesh()
        {
            float halfW = goalWidth * 0.5f;
            float cell = Mathf.Clamp(meshCellSize, 0.07f, 0.30f);

            int nx = Mathf.Max(8, Mathf.RoundToInt(goalWidth / cell));
            int ny = Mathf.Max(6, Mathf.RoundToInt(goalHeight / cell));
            float maxD = Mathf.Max(topDepth, bottomDepth);
            int nz = Mathf.Max(6, Mathf.RoundToInt(maxD / cell));

            var verts = new List<Vector3>((nx + 1) * (ny + 1) * 3);
            var uvs = new List<Vector2>((nx + 1) * (ny + 1) * 3);
            var cols = new List<Color>((nx + 1) * (ny + 1) * 3);
            var tris = new List<int>(nx * ny * 24);

            // GridRepeatU/V in GoalNetProcedural.shader defaults to 3.0 -> divide by 3.0 so visualSquaresPerMeter maps 1:1
            float uvScale = Mathf.Max(1f, visualSquaresPerMeter) / 3.0f;

            bool IsPinnedGridCoord(int ix, int iy, int iz)
            {
                // Front mouth posts & crossbar (iz == 0)
                if (iz == 0 && (iy == ny || ix == 0 || ix == nx)) return true;
                // Bottom ground bars (iy == 0 along side & back edges)
                if (pinBottomGroundBars && iy == 0 && (ix == 0 || ix == nx || iz == nz)) return true;
                // Top-rear support
                if (iy == ny && iz == nz)
                {
                    if (rearSupportStyle == RearSupportStyle.FullBoxFrame) return true;
                    // StadiumStanchionCable: pin outer top-rear corners + tension corner tabs so center roof & back can billow freely!
                    int cornerSpan = Mathf.Max(1, nx / 18);
                    if (ix <= cornerSpan || ix >= nx - cornerSpan) return true;
                }
                return false;
            }

            bool IsCableAnchorCoord(int ix, int iy, int iz)
            {
                bool atXEnd = (ix == 0 || ix == nx);
                bool atTopCorner = (iy == ny) && atXEnd && (iz == 0 || iz == nz);
                bool atRearBaseCorner = (iy == 0) && atXEnd && (iz == nz);
                return atTopCorner || atRearBaseCorner;
            }

            bool IsSupportRopeCoord(int ix, int iy, int iz)
            {
                // High-tensile braided perimeter/headline support cables along roof & rear ridges
                if (iy == ny && (iz == nz || ix == 0 || ix == nx)) return true;
                if (iz == nz && (ix == 0 || ix == nx)) return true;
                return false;
            }

            Color EvalPhysicsVertexColor(int ix, int iy, int iz)
            {
                if (IsPinnedGridCoord(ix, iy, iz))
                {
                    return IsCableAnchorCoord(ix, iy, iz) ? new Color(0f, 0f, 1f, 1f) : Color.black;
                }
                if (IsSupportRopeCoord(ix, iy, iz)) return new Color(1f, 0f, 0f, 1f);
                return Color.white;
            }

            Vector3 EvalLocalPos(int ix, int iy, int iz)
            {
                float fx = (float)ix / nx;
                float fy = (float)iy / ny;
                float fz = (float)iz / nz;

                float x = Mathf.Lerp(-halfW, halfW, fx);
                float y = Mathf.Lerp(0f, goalHeight, fy);
                float depthAtY = Mathf.Lerp(bottomDepth, topDepth, fy);
                float z = fz * depthAtY;

                // Slight outward stanchion flare at top-rear corners for authentic stadium tension silhouette
                if (rearSupportStyle == RearSupportStyle.StadiumStanchionCable && iy == ny && iz == nz)
                {
                    y += 0.04f;
                }
                return new Vector3(x, y, z);
            }

            // 1. Back Panel (iz == nz, ix: 0..nx, iy: 0..ny) — normal facing -Z (into goal)
            int baseBack = verts.Count;
            for (int iy = 0; iy <= ny; iy++)
            {
                for (int ix = 0; ix <= nx; ix++)
                {
                    Vector3 p = EvalLocalPos(ix, iy, nz);
                    verts.Add(p);
                    uvs.Add(new Vector2((p.x + halfW) * uvScale, p.y * uvScale));
                    cols.Add(EvalPhysicsVertexColor(ix, iy, nz));
                }
            }
            AppendGridTriangles(tris, baseBack, nx, ny, false);

            // 2. Top Roof Panel (iy == ny, ix: 0..nx, iz: 0..nz) — normal facing -Y (down into goal)
            int baseTop = verts.Count;
            for (int iz = 0; iz <= nz; iz++)
            {
                for (int ix = 0; ix <= nx; ix++)
                {
                    Vector3 p = EvalLocalPos(ix, ny, iz);
                    verts.Add(p);
                    uvs.Add(new Vector2((p.x + halfW) * uvScale, p.z * uvScale));
                    cols.Add(EvalPhysicsVertexColor(ix, ny, iz));
                }
            }
            AppendGridTriangles(tris, baseTop, nx, nz, true);

            // 3. Left Side Panel (ix == 0, iz: 0..nz, iy: 0..ny) — normal facing +X (into goal)
            int baseLeft = verts.Count;
            for (int iy = 0; iy <= ny; iy++)
            {
                for (int iz = 0; iz <= nz; iz++)
                {
                    Vector3 p = EvalLocalPos(0, iy, iz);
                    verts.Add(p);
                    uvs.Add(new Vector2(p.z * uvScale, p.y * uvScale));
                    cols.Add(EvalPhysicsVertexColor(0, iy, iz));
                }
            }
            AppendGridTriangles(tris, baseLeft, nz, ny, false);

            // 4. Right Side Panel (ix == nx, iz: 0..nz, iy: 0..ny) — normal facing -X (into goal)
            int baseRight = verts.Count;
            for (int iy = 0; iy <= ny; iy++)
            {
                for (int iz = 0; iz <= nz; iz++)
                {
                    Vector3 p = EvalLocalPos(nx, iy, iz);
                    verts.Add(p);
                    uvs.Add(new Vector2(p.z * uvScale, p.y * uvScale));
                    cols.Add(EvalPhysicsVertexColor(nx, iy, iz));
                }
            }
            AppendGridTriangles(tris, baseRight, nz, ny, true);

            var mesh = new Mesh
            {
                name = $"GoalNet_{sizePreset}_{goalWidth:F2}x{goalHeight:F2}"
            };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendGridTriangles(List<int> tris, int baseVertex, int segU, int segV, bool flipWinding)
        {
            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i00 = baseVertex + v * stride + u;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;

                    // Alternating checkerboard diagonal split prevents directional shear bias!
                    bool alt = ((u + v) & 1) == 1;
                    if (!flipWinding)
                    {
                        if (!alt)
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i11);
                            tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i01); tris.Add(i10);
                            tris.Add(i10); tris.Add(i01); tris.Add(i11);
                        }
                    }
                    else
                    {
                        if (!alt)
                        {
                            tris.Add(i00); tris.Add(i11); tris.Add(i01);
                            tris.Add(i00); tris.Add(i10); tris.Add(i11);
                        }
                        else
                        {
                            tris.Add(i00); tris.Add(i10); tris.Add(i01);
                            tris.Add(i10); tris.Add(i11); tris.Add(i01);
                        }
                    }
                }
            }
        }

        public void RebuildGoalFrameGeometry()
        {
            Transform existing = transform.Find(FrameRootName);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var frameGo = new GameObject(FrameRootName);
            frameGo.transform.SetParent(transform, false);
            frameGo.transform.localPosition = Vector3.zero;
            frameGo.transform.localRotation = Quaternion.identity;
            frameGo.transform.localScale = Vector3.one;

            Material postMat = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                "Assets/GoalNetPhysicsPro/Runtime/Materials/M_GoalPost.mat",
                new Color(0.95f, 0.96f, 0.98f, 1f), 0.68f, 0.10f);

            Material supportMat = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                "Assets/GoalNetPhysicsPro/Runtime/Materials/M_GoalSupport.mat",
                new Color(0.22f, 0.25f, 0.28f, 1f), 0.45f, 0.55f);

            PhysicMaterial postPhysMat = GoalNetMaterialHelper.GetOrCreatePhysicMaterial(
                "Assets/GoalNetPhysicsPro/Runtime/Materials/PM_GoalPost.physicMaterial",
                0.78f, 0.12f);

            float halfW = goalWidth * 0.5f;

            // Front Posts & Crossbar (in local space of Goal GameObject!)
            CreateLocalCylinder(frameGo.transform, "Post_Left", new Vector3(-halfW, 0f, 0f), new Vector3(-halfW, goalHeight, 0f), postRadius, postMat, postPhysMat);
            CreateLocalCylinder(frameGo.transform, "Post_Right", new Vector3(halfW, 0f, 0f), new Vector3(halfW, goalHeight, 0f), postRadius, postMat, postPhysMat);
            CreateLocalCylinder(frameGo.transform, "Crossbar", new Vector3(-halfW, goalHeight, 0f), new Vector3(halfW, goalHeight, 0f), postRadius, postMat, postPhysMat);
            CreateLocalSphere(frameGo.transform, "Corner_Left", new Vector3(-halfW, goalHeight, 0f), postRadius, postMat, postPhysMat);
            CreateLocalSphere(frameGo.transform, "Corner_Right", new Vector3(halfW, goalHeight, 0f), postRadius, postMat, postPhysMat);

            // Ground base frame (visual only - no colliders to avoid tripping rolling balls inside the goal)
            float baseR = postRadius * 0.42f;
            CreateLocalCylinder(frameGo.transform, "GroundBar_Left", new Vector3(-halfW, baseR, 0f), new Vector3(-halfW, baseR, bottomDepth), baseR, supportMat, null);
            CreateLocalCylinder(frameGo.transform, "GroundBar_Right", new Vector3(halfW, baseR, 0f), new Vector3(halfW, baseR, bottomDepth), baseR, supportMat, null);
            CreateLocalCylinder(frameGo.transform, "GroundBar_Rear", new Vector3(-halfW, baseR, bottomDepth), new Vector3(halfW, baseR, bottomDepth), baseR, supportMat, null);

            if (rearSupportStyle == RearSupportStyle.StadiumStanchionCable)
            {
                float stanchionX = halfW + 0.48f;
                float stanchionZ = bottomDepth + 0.65f;
                float stanchionH = goalHeight + 0.42f;
                float sR = postRadius * 0.58f;
                CreateLocalCylinder(frameGo.transform, "Stanchion_RearLeft", new Vector3(-stanchionX, 0f, stanchionZ), new Vector3(-stanchionX, stanchionH, stanchionZ), sR, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "Stanchion_RearRight", new Vector3(stanchionX, 0f, stanchionZ), new Vector3(stanchionX, stanchionH, stanchionZ), sR, supportMat, null);
                // Tension guy-wires from stanchion top to net top-rear corners
                CreateLocalCylinder(frameGo.transform, "TensionCable_Left", new Vector3(-stanchionX, stanchionH, stanchionZ), new Vector3(-halfW, goalHeight + 0.04f, topDepth), 0.008f, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "TensionCable_Right", new Vector3(stanchionX, stanchionH, stanchionZ), new Vector3(halfW, goalHeight + 0.04f, topDepth), 0.008f, supportMat, null);
            }
            else
            {
                float boxR = postRadius * 0.52f;
                CreateLocalCylinder(frameGo.transform, "TopBar_Left", new Vector3(-halfW, goalHeight, 0f), new Vector3(-halfW, goalHeight, topDepth), boxR, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "TopBar_Right", new Vector3(halfW, goalHeight, 0f), new Vector3(halfW, goalHeight, topDepth), boxR, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "TopBar_Rear", new Vector3(-halfW, goalHeight, topDepth), new Vector3(halfW, goalHeight, topDepth), boxR, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "RearStrut_Left", new Vector3(-halfW, 0f, bottomDepth), new Vector3(-halfW, goalHeight, topDepth), boxR, supportMat, null);
                CreateLocalCylinder(frameGo.transform, "RearStrut_Right", new Vector3(halfW, 0f, bottomDepth), new Vector3(halfW, goalHeight, topDepth), boxR, supportMat, null);
            }
        }

        private static void CreateLocalCylinder(Transform parent, string partName, Vector3 localA, Vector3 localB, float radius, Material mat, PhysicMaterial physMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = partName;
            go.transform.SetParent(parent, false);

            Vector3 dir = localB - localA;
            float len = dir.magnitude;
            go.transform.localPosition = (localA + localB) * 0.5f;
            go.transform.localRotation = len > 1e-5f ? Quaternion.FromToRotation(Vector3.up, dir / len) : Quaternion.identity;
            go.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            var col = go.GetComponent<CapsuleCollider>();
            if (physMat != null && col != null)
            {
                col.sharedMaterial = physMat;
            }
            else if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private static void CreateLocalSphere(Transform parent, string partName, Vector3 localPos, float radius, Material mat, PhysicMaterial physMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * (radius * 2f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            var col = go.GetComponent<SphereCollider>();
            if (physMat != null && col != null) col.sharedMaterial = physMat;
            else if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }
    }

    public static class GoalNetMaterialHelper
    {
        public static Material GetOrCreateLitMaterial(string assetPath, Color color, float smoothness, float metallic)
        {
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
#endif
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) return null;

            var mat = new Material(sh)
            {
                name = System.IO.Path.GetFileNameWithoutExtension(assetPath)
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

#if UNITY_EDITOR
            EnsureAssetFolderExists(assetPath);
            AssetDatabase.CreateAsset(mat, assetPath);
#endif
            return mat;
        }

        public static PhysicMaterial GetOrCreatePhysicMaterial(string assetPath, float bounciness, float dynamicFriction, float staticFriction = 0.15f, PhysicMaterialCombine bounceCombine = PhysicMaterialCombine.Maximum)
        {
#if UNITY_EDITOR
            PhysicMaterial existing = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(assetPath);
            if (existing != null) return existing;
#endif
            var pm = new PhysicMaterial(System.IO.Path.GetFileNameWithoutExtension(assetPath))
            {
                bounciness = bounciness,
                dynamicFriction = dynamicFriction,
                staticFriction = staticFriction,
                frictionCombine = PhysicMaterialCombine.Average,
                bounceCombine = bounceCombine
            };

#if UNITY_EDITOR
            EnsureAssetFolderExists(assetPath);
            AssetDatabase.CreateAsset(pm, assetPath);
#endif
            return pm;
        }

#if UNITY_EDITOR
        public static void EnsureAssetFolderExists(string assetPath)
        {
            string dir = System.IO.Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(dir) || AssetDatabase.IsValidFolder(dir)) return;
            string[] parts = dir.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
#endif
    }
}
