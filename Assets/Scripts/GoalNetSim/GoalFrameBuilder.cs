using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetSim
{
    public class GoalFrameBuilder : MonoBehaviour
    {
        public const string FrameRootName = "GoalFrame_Generated";

        [Header("Standard Goal Dimensions (Matching SM_GoalNet)")]
        public float halfWidth = 3.718f;
        public float crossbarHeight = 2.500f;
        public float mouthZ = 0.006f;
        public float postRadius = 0.060f;
        public float groundBarDepth = 2.297f;
        public float rearStanchionHalfWidth = 4.335f;
        public float rearStanchionHeight = 3.015f;
        public float rearStanchionZ = 3.346f;

        private void Awake()
        {
            EnsureBuilt();
        }

        public void EnsureBuilt()
        {
            Transform parentRoot = transform;
            Transform existing = parentRoot.Find(FrameRootName);
            if (existing != null)
            {
                // If built in world space properly, keep it; otherwise rebuild cleanly
                if (existing.childCount >= 7) return;
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var frameGo = new GameObject(FrameRootName);
            frameGo.transform.SetParent(parentRoot, false);
            // Counteract SM_GoalNet's -90 X rotation so GoalFrame_Generated sits aligned with Unity World Space!
            frameGo.transform.position = Vector3.zero;
            frameGo.transform.rotation = Quaternion.identity;
            frameGo.transform.localScale = Vector3.one;
            // Ensure world identity regardless of parent rotation
            Matrix4x4 invParent = parentRoot.worldToLocalMatrix;
            frameGo.transform.localPosition = invParent.MultiplyPoint3x4(Vector3.zero);
            frameGo.transform.localRotation = Quaternion.Inverse(parentRoot.rotation);

            Material postMat = GetOrCreateLitMaterial(
                "Assets/Scripts/GoalNetSim/Materials/M_GoalPost.mat",
                new Color(0.95f, 0.96f, 0.97f, 1f),
                0.65f, 0.10f);

            Material supportMat = GetOrCreateLitMaterial(
                "Assets/Scripts/GoalNetSim/Materials/M_GoalSupport.mat",
                new Color(0.24f, 0.26f, 0.29f, 1f),
                0.45f, 0.55f);

            PhysicMaterial postPhysMat = GetOrCreatePhysicMaterial(
                "Assets/Scripts/GoalNetSim/Materials/PM_GoalPost.physicMaterial",
                0.78f, 0.12f);

            // Front Left & Right Posts + Crossbar (with CapsuleColliders for post-in ricochet!)
            CreateCylinderPart(frameGo.transform, "Post_Left",
                new Vector3(-halfWidth, 0f, mouthZ),
                new Vector3(-halfWidth, crossbarHeight, mouthZ),
                postRadius, postMat, postPhysMat);

            CreateCylinderPart(frameGo.transform, "Post_Right",
                new Vector3(halfWidth, 0f, mouthZ),
                new Vector3(halfWidth, crossbarHeight, mouthZ),
                postRadius, postMat, postPhysMat);

            CreateCylinderPart(frameGo.transform, "Crossbar",
                new Vector3(-halfWidth, crossbarHeight, mouthZ),
                new Vector3(halfWidth, crossbarHeight, mouthZ),
                postRadius, postMat, postPhysMat);

            CreateCornerSphere(frameGo.transform, "Corner_Left", new Vector3(-halfWidth, crossbarHeight, mouthZ), postRadius, postMat, postPhysMat);
            CreateCornerSphere(frameGo.transform, "Corner_Right", new Vector3(halfWidth, crossbarHeight, mouthZ), postRadius, postMat, postPhysMat);

            // Ground base bars (visual only - no colliders to avoid tripping balls inside goal)
            float baseR = 0.025f;
            CreateCylinderPart(frameGo.transform, "GroundBar_Left",
                new Vector3(-halfWidth, baseR, mouthZ),
                new Vector3(-halfWidth, baseR, groundBarDepth),
                baseR, supportMat, null);

            CreateCylinderPart(frameGo.transform, "GroundBar_Right",
                new Vector3(halfWidth, baseR, mouthZ),
                new Vector3(halfWidth, baseR, groundBarDepth),
                baseR, supportMat, null);

            CreateCylinderPart(frameGo.transform, "GroundBar_Rear",
                new Vector3(-halfWidth, baseR, groundBarDepth),
                new Vector3(halfWidth, baseR, groundBarDepth),
                baseR, supportMat, null);

            // Rear stadium stanchions supporting top-rear tension cable
            float stanchionR = 0.036f;
            CreateCylinderPart(frameGo.transform, "Stanchion_RearLeft",
                new Vector3(-rearStanchionHalfWidth, 0f, rearStanchionZ),
                new Vector3(-rearStanchionHalfWidth, rearStanchionHeight, rearStanchionZ),
                stanchionR, supportMat, null);

            CreateCylinderPart(frameGo.transform, "Stanchion_RearRight",
                new Vector3(rearStanchionHalfWidth, 0f, rearStanchionZ),
                new Vector3(rearStanchionHalfWidth, rearStanchionHeight, rearStanchionZ),
                stanchionR, supportMat, null);

            // Apply turf material to Ground if present
            EnsurePitchTurfMaterial();
        }

        public static void EnsurePitchTurfMaterial()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) return;
            var mr = ground.GetComponent<MeshRenderer>();
            if (mr == null) return;

            Material turfMat = GetOrCreateLitMaterial(
                "Assets/Scripts/GoalNetSim/Materials/M_PitchTurf.mat",
                new Color(0.15f, 0.40f, 0.17f, 1f),
                0.15f, 0.0f);

            if (turfMat != null)
            {
                mr.sharedMaterial = turfMat;
            }

            var mc = ground.GetComponent<Collider>();
            if (mc != null)
            {
                PhysicMaterial turfPhysMat = GetOrCreatePhysicMaterial(
                    "Assets/Scripts/GoalNetSim/Materials/PM_PitchTurf.physicMaterial",
                    0.28f, 0.62f, 0.68f, PhysicMaterialCombine.Minimum);
                if (turfPhysMat != null)
                {
                    mc.sharedMaterial = turfPhysMat;
                }
            }
        }

        private static void CreateCylinderPart(
            Transform parent, string name,
            Vector3 a, Vector3 b, float radius,
            Material mat, PhysicMaterial physMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);

            Vector3 dir = b - a;
            float len = dir.magnitude;
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            go.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            var oldCol = go.GetComponent<CapsuleCollider>();
            if (physMat != null && oldCol != null)
            {
                oldCol.sharedMaterial = physMat;
            }
            else if (oldCol != null)
            {
                if (Application.isPlaying) Destroy(oldCol);
                else DestroyImmediate(oldCol);
            }
        }

        private static void CreateCornerSphere(
            Transform parent, string name, Vector3 pos, float radius,
            Material mat, PhysicMaterial physMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (radius * 2f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            var col = go.GetComponent<SphereCollider>();
            if (col != null && physMat != null) col.sharedMaterial = physMat;
        }

        private static Material GetOrCreateLitMaterial(string assetPath, Color color, float smoothness, float metallic)
        {
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
#endif
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

#if UNITY_EDITOR
            EnsureParentDir(assetPath);
            AssetDatabase.CreateAsset(mat, assetPath);
            AssetDatabase.SaveAssets();
#endif
            return mat;
        }

        private static PhysicMaterial GetOrCreatePhysicMaterial(
            string assetPath,
            float bounciness,
            float dynamicFriction,
            float staticFriction = -1f,
            PhysicMaterialCombine bounceCombine = PhysicMaterialCombine.Maximum)
        {
#if UNITY_EDITOR
            PhysicMaterial existing = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(assetPath);
            if (existing != null) return existing;
#endif
            float sf = staticFriction >= 0f ? staticFriction : dynamicFriction;
            var pm = new PhysicMaterial(System.IO.Path.GetFileNameWithoutExtension(assetPath))
            {
                bounciness = bounciness,
                bounceCombine = bounceCombine,
                dynamicFriction = dynamicFriction,
                staticFriction = sf
            };
#if UNITY_EDITOR
            EnsureParentDir(assetPath);
            AssetDatabase.CreateAsset(pm, assetPath);
            AssetDatabase.SaveAssets();
#endif
            return pm;
        }

#if UNITY_EDITOR
        private static void EnsureParentDir(string assetPath)
        {
            string dir = System.IO.Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                string[] parts = dir.Split('/');
                string cur = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = cur + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next))
                    {
                        AssetDatabase.CreateFolder(cur, parts[i]);
                    }
                    cur = next;
                }
            }
        }
#endif
    }
}
