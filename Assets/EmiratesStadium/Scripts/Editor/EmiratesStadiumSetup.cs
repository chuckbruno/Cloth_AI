#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmiratesStadium.Editor
{
    /// <summary>
    /// Automates Unity URP material creation, texture binding, FBX external material remapping,
    /// and one-click assignment for the Emirates Stadium asset package.
    /// </summary>
    public static class EmiratesStadiumSetup
    {
        private const string TexturesFolder = "Assets/EmiratesStadium/Textures";
        private const string MaterialsFolder = "Assets/EmiratesStadium/Materials";
        private const string RootAssetFolder = "Assets/EmiratesStadium";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private class MaterialSpec
        {
            public string Name;
            public Color BaseColor = Color.white;
            public string AlbedoTex;
            public string NormalTex;
            public float BumpScale = 1.0f;
            public float Metallic;
            public float Smoothness = 0.5f;
            public bool IsTransparent;
            public bool IsEmissive;
            public string EmissionTex;
            public Color EmissionColor = Color.black;
            public float EmissionIntensity = 1.0f;
            public Vector2 Tiling = Vector2.one;
        }

        private static readonly MaterialSpec[] MaterialSpecs = new[]
        {
            new MaterialSpec
            {
                Name = "Mat_Seats_Lower",
                BaseColor = Color.white,
                AlbedoTex = "seats_albedo",
                NormalTex = "seats_normal",
                BumpScale = 1.15f,
                Metallic = 0.05f,
                Smoothness = 0.42f,
                Tiling = new Vector2(8f, 4f)
            },
            new MaterialSpec
            {
                Name = "Mat_Seats_Upper",
                BaseColor = new Color(0.96f, 0.96f, 0.96f, 1f),
                AlbedoTex = "seats_albedo",
                NormalTex = "seats_normal",
                BumpScale = 1.15f,
                Metallic = 0.05f,
                Smoothness = 0.40f,
                Tiling = new Vector2(10f, 5f)
            },
            new MaterialSpec
            {
                Name = "Mat_Seats_White",
                BaseColor = new Color(0.95f, 0.95f, 0.96f, 1f),
                NormalTex = "seats_normal",
                BumpScale = 1.0f,
                Metallic = 0.05f,
                Smoothness = 0.45f,
                Tiling = new Vector2(8f, 4f)
            },
            new MaterialSpec
            {
                Name = "Mat_Concrete",
                BaseColor = Color.white,
                AlbedoTex = "concrete_albedo",
                NormalTex = "concrete_normal",
                BumpScale = 0.9f,
                Metallic = 0.0f,
                Smoothness = 0.22f,
                Tiling = new Vector2(6f, 6f)
            },
            new MaterialSpec
            {
                Name = "Mat_Glass_Boxes",
                BaseColor = new Color(0.20f, 0.30f, 0.40f, 0.48f),
                Metallic = 0.25f,
                Smoothness = 0.92f,
                IsTransparent = true
            },
            new MaterialSpec
            {
                Name = "Mat_LED_Ribbon",
                BaseColor = Color.white,
                AlbedoTex = "led_ribbon_albedo",
                Metallic = 0.0f,
                Smoothness = 0.35f,
                IsEmissive = true,
                EmissionTex = "led_ribbon_albedo",
                EmissionColor = Color.white,
                EmissionIntensity = 2.2f,
                Tiling = new Vector2(4f, 1f)
            },
            new MaterialSpec
            {
                Name = "Mat_Roof_Metal",
                BaseColor = Color.white,
                AlbedoTex = "roof_metal_albedo",
                Metallic = 0.72f,
                Smoothness = 0.62f,
                Tiling = new Vector2(8f, 4f)
            },
            new MaterialSpec
            {
                Name = "Mat_Roof_Translucent",
                BaseColor = new Color(0.84f, 0.90f, 0.95f, 0.38f),
                Metallic = 0.05f,
                Smoothness = 0.78f,
                IsTransparent = true
            },
            new MaterialSpec
            {
                Name = "Mat_Steel_Truss",
                BaseColor = new Color(0.76f, 0.78f, 0.81f, 1f),
                Metallic = 0.82f,
                Smoothness = 0.58f
            },
            new MaterialSpec
            {
                Name = "Mat_Floodlights",
                BaseColor = new Color(1.0f, 0.98f, 0.94f, 1f),
                Metallic = 0.1f,
                Smoothness = 0.85f,
                IsEmissive = true,
                EmissionColor = new Color(1.0f, 0.97f, 0.90f, 1f),
                EmissionIntensity = 5.0f
            },
            new MaterialSpec
            {
                Name = "Mat_Tunnel_Red",
                BaseColor = new Color(0.74f, 0.09f, 0.14f, 1f),
                NormalTex = "concrete_normal",
                BumpScale = 0.4f,
                Metallic = 0.05f,
                Smoothness = 0.35f
            },
            new MaterialSpec
            {
                Name = "Mat_Tunnel_Dark",
                BaseColor = new Color(0.11f, 0.12f, 0.14f, 1f),
                Metallic = 0.05f,
                Smoothness = 0.25f,
                IsEmissive = true,
                EmissionColor = new Color(0.18f, 0.16f, 0.14f, 1f),
                EmissionIntensity = 0.35f
            },
            new MaterialSpec
            {
                Name = "Mat_Scoreboard",
                BaseColor = Color.white,
                AlbedoTex = "scoreboard_albedo",
                Metallic = 0.0f,
                Smoothness = 0.30f,
                IsEmissive = true,
                EmissionTex = "scoreboard_albedo",
                EmissionColor = Color.white,
                EmissionIntensity = 2.4f
            },
            new MaterialSpec
            {
                Name = "Mat_Exterior_Facade",
                BaseColor = Color.white,
                AlbedoTex = "facade_albedo",
                NormalTex = "facade_normal",
                BumpScale = 1.0f,
                Metallic = 0.55f,
                Smoothness = 0.74f,
                Tiling = new Vector2(12f, 3f)
            },
            new MaterialSpec
            {
                Name = "Mat_Dugout_Glass",
                BaseColor = new Color(0.72f, 0.84f, 0.92f, 0.32f),
                Metallic = 0.15f,
                Smoothness = 0.94f,
                IsTransparent = true
            }
        };

        [MenuItem("Tools/Emirates Stadium/1. Setup URP Materials")]
        public static void SetupUrpMaterials()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                EditorUtility.DisplayDialog(
                    "Emirates Stadium Setup",
                    $"Shader '{UrpLitShaderName}' was not found. Please ensure Universal Render Pipeline (URP) is installed and active.",
                    "OK");
                return;
            }

            EnsureFolderExists(RootAssetFolder);
            EnsureFolderExists(MaterialsFolder);

            Dictionary<string, Texture2D> textures = ScanTextures(TexturesFolder);
            ConfigureNormalMaps(textures);

            Dictionary<string, Material> createdMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            try
            {
                for (int i = 0; i < MaterialSpecs.Length; i++)
                {
                    MaterialSpec spec = MaterialSpecs[i];
                    EditorUtility.DisplayProgressBar(
                        "Setting up Emirates Stadium URP Materials",
                        $"Configuring {spec.Name} ({i + 1}/{MaterialSpecs.Length})",
                        (float)i / MaterialSpecs.Length);

                    Material mat = CreateOrUpdateMaterial(spec, urpLit, textures);
                    createdMaterials[spec.Name] = mat;
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                int remappedFbxCount = RemapFbxMaterials(createdMaterials);

                Debug.Log(
                    $"[EmiratesStadiumSetup] Successfully created/updated {createdMaterials.Count} URP materials in '{MaterialsFolder}'. " +
                    $"Found {textures.Count} textures in '{TexturesFolder}'. Remapped {remappedFbxCount} FBX asset(s).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Tools/Emirates Stadium/2. Bind Materials To Selected Object")]
        public static void BindMaterialsToSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog(
                    "Emirates Stadium Setup",
                    "Please select the Emirates Stadium root GameObject in the Hierarchy first.",
                    "OK");
                return;
            }

            Dictionary<string, Material> matMap = LoadMaterialsFromFolder(MaterialsFolder);
            if (matMap.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Emirates Stadium Setup",
                    $"No materials found in '{MaterialsFolder}'. Run '1. Setup URP Materials' first.",
                    "OK");
                return;
            }

            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>(true);
            int boundSlots = 0;

            Undo.RecordObjects(renderers, "Bind Emirates Stadium URP Materials");

            foreach (Renderer renderer in renderers)
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < shared.Length; i++)
                {
                    Material current = shared[i];
                    string lookupName = current != null ? CleanMaterialName(current.name) : CleanMaterialName(renderer.gameObject.name);

                    if (matMap.TryGetValue(lookupName, out Material replacement) && current != replacement)
                    {
                        shared[i] = replacement;
                        changed = true;
                        boundSlots++;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = shared;
                    EditorUtility.SetDirty(renderer);
                }
            }

            Debug.Log($"[EmiratesStadiumSetup] Bound {boundSlots} material slot(s) across {renderers.Length} renderer(s) under '{selected.name}'.");
        }

        private static Material CreateOrUpdateMaterial(MaterialSpec spec, Shader urpLit, Dictionary<string, Texture2D> textures)
        {
            string assetPath = $"{MaterialsFolder}/{spec.Name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;

            if (isNew)
            {
                mat = new Material(urpLit) { name = spec.Name };
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor(BaseColorId, spec.BaseColor);
            mat.SetFloat(MetallicId, spec.Metallic);
            mat.SetFloat(SmoothnessId, spec.Smoothness);
            mat.SetFloat(AlphaClipId, 0f);

            // Albedo texture
            if (!string.IsNullOrEmpty(spec.AlbedoTex) && textures.TryGetValue(spec.AlbedoTex, out Texture2D albedo))
            {
                mat.SetTexture(BaseMapId, albedo);
                mat.SetTextureScale(BaseMapId, spec.Tiling);
            }
            else
            {
                mat.SetTexture(BaseMapId, null);
            }

            // Normal map
            if (!string.IsNullOrEmpty(spec.NormalTex) && textures.TryGetValue(spec.NormalTex, out Texture2D normal))
            {
                mat.SetTexture(BumpMapId, normal);
                mat.SetFloat(BumpScaleId, spec.BumpScale);
                mat.SetTextureScale(BumpMapId, spec.Tiling);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture(BumpMapId, null);
                mat.DisableKeyword("_NORMALMAP");
            }

            // Surface type: Transparent vs Opaque
            if (spec.IsTransparent)
            {
                ConfigureUrpTransparent(mat);
            }
            else
            {
                ConfigureUrpOpaque(mat);
            }

            // Emission
            if (spec.IsEmissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

                if (!string.IsNullOrEmpty(spec.EmissionTex) && textures.TryGetValue(spec.EmissionTex, out Texture2D emTex))
                {
                    mat.SetTexture(EmissionMapId, emTex);
                    mat.SetTextureScale(EmissionMapId, spec.Tiling);
                }
                else
                {
                    mat.SetTexture(EmissionMapId, null);
                }

                // Linear HDR emission color
                Color hdrColor = spec.EmissionColor.linear * Mathf.Pow(2f, Mathf.Log(Mathf.Max(spec.EmissionIntensity, 0.001f), 2f));
                mat.SetColor(EmissionColorId, hdrColor);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture(EmissionMapId, null);
                mat.SetColor(EmissionColorId, Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void ConfigureUrpOpaque(Material mat)
        {
            mat.SetFloat(SurfaceId, 0f); // Opaque
            mat.SetFloat(BlendId, 0f);
            mat.SetInt(SrcBlendId, (int)BlendMode.One);
            mat.SetInt(DstBlendId, (int)BlendMode.Zero);
            mat.SetInt(ZWriteId, 1);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)RenderQueue.Geometry;
        }

        private static void ConfigureUrpTransparent(Material mat)
        {
            mat.SetFloat(SurfaceId, 1f); // Transparent
            mat.SetFloat(BlendId, 0f);   // Alpha blend
            mat.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            mat.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt(ZWriteId, 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static int RemapFbxMaterials(Dictionary<string, Material> createdMaterials)
        {
            if (!AssetDatabase.IsValidFolder(RootAssetFolder))
                return 0;

            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { RootAssetFolder });
            int remappedCount = 0;

            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                    continue;

                bool changed = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (UnityEngine.Object sub in subAssets)
                {
                    if (sub is Material embeddedMat)
                    {
                        string cleanName = CleanMaterialName(embeddedMat.name);
                        if (createdMaterials.TryGetValue(cleanName, out Material targetMat))
                        {
                            var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), embeddedMat.name);
                            importer.AddRemap(identifier, targetMat);
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    remappedCount++;
                }
            }

            return remappedCount;
        }

        private static Dictionary<string, Texture2D> ScanTextures(string folder)
        {
            var result = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogWarning($"[EmiratesStadiumSetup] Textures folder '{folder}' does not exist yet. Materials will be created without textures.");
                return result;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null)
                {
                    string key = Path.GetFileNameWithoutExtension(path);
                    result[key] = tex;
                }
            }

            return result;
        }

        private static void ConfigureNormalMaps(Dictionary<string, Texture2D> textures)
        {
            foreach (KeyValuePair<string, Texture2D> kvp in textures)
            {
                if (!kvp.Key.EndsWith("_normal", StringComparison.OrdinalIgnoreCase))
                    continue;

                string path = AssetDatabase.GetAssetPath(kvp.Value);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
            }
        }

        private static Dictionary<string, Material> LoadMaterialsFromFolder(string folder)
        {
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            if (!AssetDatabase.IsValidFolder(folder))
                return map;

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null)
                {
                    map[mat.name] = mat;
                }
            }

            return map;
        }

        private static string CleanMaterialName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
                return string.Empty;

            // Strip Blender/Unity suffixes like " (Instance)" or ".001"
            string cleaned = rawName.Replace(" (Instance)", string.Empty).Trim();
            int dotIdx = cleaned.IndexOf('.');
            if (dotIdx > 0)
            {
                cleaned = cleaned.Substring(0, dotIdx);
            }
            return cleaned;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
