using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetSim
{
    [RequireComponent(typeof(MeshRenderer))]
    public class GoalNetVisualController : MonoBehaviour
    {
        public bool useProceduralCutoutNet = true;

        [SerializeField]
        private Material originalNetMaterial;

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

            if (originalNetMaterial == null)
            {
#if UNITY_EDITOR
                originalNetMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/M_Net.mat");
#endif
                if (originalNetMaterial == null)
                {
                    originalNetMaterial = _renderer.sharedMaterial;
                }
            }

            if (proceduralNetMaterial == null)
            {
                proceduralNetMaterial = GetOrCreateProceduralMaterial();
            }

            if (proceduralNetMaterial != null)
            {
                proceduralNetMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                if (proceduralNetMaterial.HasProperty("_CordWidth"))
                {
                    proceduralNetMaterial.SetFloat("_CordWidth", 0.085f);
                }
            }

            _renderer.sharedMaterial = useProceduralCutoutNet && proceduralNetMaterial != null
                ? proceduralNetMaterial
                : originalNetMaterial;
        }

        public void ToggleNetVisual()
        {
            useProceduralCutoutNet = !useProceduralCutoutNet;
            ApplyMaterial();
        }

        private static Material GetOrCreateProceduralMaterial()
        {
            const string matPath = "Assets/Scripts/GoalNetSim/Materials/M_Net_Procedural.mat";
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;
#endif
            Shader sh = Shader.Find("Custom/GoalNetProcedural");
            if (sh == null) return null;

            var mat = new Material(sh);
            mat.SetColor("_CordColor", new Color(0.95f, 0.96f, 0.98f, 1f));
            mat.SetColor("_ShadowTint", new Color(0.55f, 0.60f, 0.66f, 1f));
            mat.SetFloat("_GridRepeatU", 3.0f);
            mat.SetFloat("_GridRepeatV", 3.0f);
            mat.SetFloat("_CordWidth", 0.085f);
            mat.SetFloat("_Cutoff", 0.40f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

#if UNITY_EDITOR
            string dir = System.IO.Path.GetDirectoryName(matPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                string[] parts = dir.Split('/');
                string cur = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = cur + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                    cur = next;
                }
            }
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
#endif
            return mat;
        }
    }
}
