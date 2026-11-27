using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetPhysicsPro
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshRenderer))]
    public class GoalNetVisualController : MonoBehaviour
    {
        [Tooltip("When enabled, renders crisp anti-aliased braided cords with transparent mesh holes.")]
        public bool useProceduralCutoutNet = true;

        [SerializeField]
        private Material fallbackNetMaterial;

        [SerializeField]
        private Material proceduralNetMaterial;

        private MeshRenderer _renderer;

        private void Awake()
        {
            ApplyMaterial();
        }

        public void ApplyMaterial()
        {
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) return;

            if (proceduralNetMaterial == null)
            {
                proceduralNetMaterial = GetOrCreateProceduralMaterial();
            }

            if (fallbackNetMaterial == null)
            {
                fallbackNetMaterial = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                    "Assets/GoalNetPhysicsPro/Runtime/Materials/M_GoalNet_SolidFallback.mat",
                    new Color(0.92f, 0.94f, 0.96f, 1f), 0.35f, 0.0f);
            }

            if (proceduralNetMaterial != null)
            {
                proceduralNetMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            _renderer.sharedMaterial = useProceduralCutoutNet && proceduralNetMaterial != null
                ? proceduralNetMaterial
                : fallbackNetMaterial;
        }

        public void ToggleNetVisual()
        {
            useProceduralCutoutNet = !useProceduralCutoutNet;
            ApplyMaterial();
        }

        private static Material GetOrCreateProceduralMaterial()
        {
            const string matPath = "Assets/GoalNetPhysicsPro/Runtime/Materials/M_GoalNet_Procedural.mat";
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null && existing.shader != null && existing.shader.name == "GoalNetPhysicsPro/GoalNetProcedural")
            {
                return existing;
            }
#endif
            Shader sh = Shader.Find("GoalNetPhysicsPro/GoalNetProcedural");
            if (sh == null) return null;

            var mat = new Material(sh)
            {
                name = "M_GoalNet_Procedural"
            };
            mat.SetColor("_CordColor", new Color(0.95f, 0.96f, 0.98f, 1f));
            mat.SetColor("_ShadowTint", new Color(0.55f, 0.60f, 0.66f, 1f));
            mat.SetFloat("_GridRepeatU", 3.0f);
            mat.SetFloat("_GridRepeatV", 3.0f);
            mat.SetFloat("_CordWidth", 0.085f);
            mat.SetFloat("_Cutoff", 0.40f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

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
