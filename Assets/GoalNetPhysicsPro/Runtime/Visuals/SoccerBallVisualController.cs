using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetPhysicsPro
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshRenderer))]
    public class SoccerBallVisualController : MonoBehaviour
    {
        [Tooltip("Use procedural 3-band match ball shader so high-RPM spin around any axis is clearly visible.")]
        public bool useStripedSpinMaterial = true;

        [SerializeField]
        private Material classicWhiteMaterial;

        [SerializeField]
        private Material stripedBallMaterial;

        private MeshRenderer _renderer;

        private void Awake()
        {
            ApplyMaterial();
        }

        public void ApplyMaterial()
        {
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) return;

            if (stripedBallMaterial == null)
            {
                stripedBallMaterial = GetOrCreateStripedMaterial();
            }
            if (classicWhiteMaterial == null)
            {
                classicWhiteMaterial = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                    "Assets/GoalNetPhysicsPro/Runtime/Materials/M_SoccerBall_ClassicWhite.mat",
                    new Color(0.96f, 0.96f, 0.97f, 1f), 0.58f, 0.0f);
            }

            _renderer.sharedMaterial = useStripedSpinMaterial && stripedBallMaterial != null
                ? stripedBallMaterial
                : classicWhiteMaterial;
        }

        public void ToggleBallVisual()
        {
            useStripedSpinMaterial = !useStripedSpinMaterial;
            ApplyMaterial();
        }

        private static Material GetOrCreateStripedMaterial()
        {
            const string matPath = "Assets/GoalNetPhysicsPro/Runtime/Materials/M_SoccerBall_Striped.mat";
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null && existing.shader != null && existing.shader.name == "GoalNetPhysicsPro/SoccerBallStriped")
            {
                return existing;
            }
#endif
            Shader sh = Shader.Find("GoalNetPhysicsPro/SoccerBallStriped");
            if (sh == null) return null;

            var mat = new Material(sh)
            {
                name = "M_SoccerBall_Striped"
            };
            mat.SetColor("_BaseWhite", new Color(0.97f, 0.98f, 0.99f, 1f));
            mat.SetColor("_StripePrimary", new Color(0.05f, 0.28f, 0.72f, 1f));
            mat.SetColor("_StripeAccent", new Color(0.98f, 0.34f, 0.08f, 1f));
            mat.SetColor("_SeamColor", new Color(0.14f, 0.16f, 0.20f, 1f));
            mat.SetFloat("_StripeWidth", 0.17f);
            mat.SetFloat("_Smoothness", 0.62f);

#if UNITY_EDITOR
            GoalNetMaterialHelper.EnsureAssetFolderExists(matPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, matPath);
#endif
            return mat;
        }
    }
}
