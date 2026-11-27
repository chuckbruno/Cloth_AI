using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GoalNetSim
{
    [RequireComponent(typeof(MeshRenderer))]
    public class SoccerBallVisualController : MonoBehaviour
    {
        public bool useStripedSpinMaterial = true;

        [SerializeField]
        private Material originalBallMaterial;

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

            if (originalBallMaterial == null && _renderer.sharedMaterial != null)
            {
                if (_renderer.sharedMaterial.shader == null || _renderer.sharedMaterial.shader.name != "Custom/SoccerBallStriped")
                {
                    originalBallMaterial = _renderer.sharedMaterial;
                }
            }

            if (stripedBallMaterial == null)
            {
                stripedBallMaterial = GetOrCreateStripedMaterial();
            }

            if (useStripedSpinMaterial && stripedBallMaterial != null)
            {
                _renderer.sharedMaterial = stripedBallMaterial;
            }
            else if (originalBallMaterial != null)
            {
                _renderer.sharedMaterial = originalBallMaterial;
            }
        }

        public void ToggleBallVisual()
        {
            useStripedSpinMaterial = !useStripedSpinMaterial;
            ApplyMaterial();
        }

        private static Material GetOrCreateStripedMaterial()
        {
            const string matPath = "Assets/Scripts/GoalNetSim/Materials/M_SoccerBall_Striped.mat";
#if UNITY_EDITOR
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null && existing.shader != null && existing.shader.name == "Custom/SoccerBallStriped")
            {
                return existing;
            }
#endif
            Shader sh = Shader.Find("Custom/SoccerBallStriped");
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
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                AssetDatabase.SaveAssets();
                DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
#endif
            return mat;
        }
    }
}
