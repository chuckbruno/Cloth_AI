#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EmiratesStadiumPBR.Editor
{
    /// <summary>
    /// Standard Unity URP 4-Channel PBR Setup Tool for Assets/EmiratesStadium_PBR.
    /// Automatically creates/updates URP Lit materials with BaseMap, NormalMap, OcclusionMap (AO),
    /// and Unity-packed MetallicSmoothness (R=Metallic, A=Smoothness), then remaps FBX materials.
    /// </summary>
    public static class EmiratesPBRSetup
    {
        private const string RootFolder      = "Assets/EmiratesStadium_PBR";
        private const string TexturesFolder  = RootFolder + "/Textures";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string ModelsFolder    = RootFolder + "/Models";
        private const string UrpLitShader    = "Universal Render Pipeline/Lit";

        private static readonly string[] AllMaterialNames =
        {
            "Mat_Seats_Lower",
            "Mat_Seats_Upper",
            "Mat_Seats_White",
            "Mat_Seats_Mosaic_White",
            "Mat_Concrete",
            "Mat_Perimeter_Wrap",
            "Mat_Glass_Boxes",
            "Mat_LED_Ribbon",
            "Mat_Roof_Metal",
            "Mat_Roof_Translucent",
            "Mat_Steel_Truss",
            "Mat_Floodlights",
            "Mat_Tunnel_Red",
            "Mat_Tunnel_Dark",
            "Mat_Scoreboard",
            "Mat_Exterior_Facade",
            "Mat_Dugout_Glass",
            "Mat_Rubber_Track"
        };

        private static readonly int BaseMapId          = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId        = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpMapId          = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId        = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId         = Shader.PropertyToID("_Metallic");
        private static readonly int MetallicGlossMapId = Shader.PropertyToID("_MetallicGlossMap");
        private static readonly int SmoothnessId       = Shader.PropertyToID("_Smoothness");
        private static readonly int OcclusionMapId     = Shader.PropertyToID("_OcclusionMap");
        private static readonly int OcclusionStrengthId= Shader.PropertyToID("_OcclusionStrength");
        private static readonly int EmissionMapId      = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColorId    = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceId          = Shader.PropertyToID("_Surface");
        private static readonly int BlendId            = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId         = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId         = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId           = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId             = Shader.PropertyToID("_Cull");

        [MenuItem("Tools/Emirates Stadium PBR/1. Setup 4-Channel URP PBR Materials", false, 1)]
        public static void SetupUrpPbrMaterials()
        {
            Shader urpLit = Shader.Find(UrpLitShader);
            if (urpLit == null)
            {
                EditorUtility.DisplayDialog(
                    "URP Shader Not Found",
                    $"Could not find '{UrpLitShader}'. Please verify Universal RP is installed and active.",
                    "OK");
                return;
            }

            EnsureFolder(MaterialsFolder);
            ConfigureNormalMapImporters();
            AssetDatabase.Refresh();

            var textures = LoadTexturesByName(TexturesFolder);
            var createdMaterials = new Dictionary<string, Material>(StringComparer.Ordinal);

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string matName in AllMaterialNames)
                {
                    string matPath = $"{MaterialsFolder}/{matName}.mat";
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(urpLit) { name = matName };
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else
                    {
                        mat.shader = urpLit;
                    }

                    ConfigureMaterial(mat, matName, textures);
                    EditorUtility.SetDirty(mat);
                    createdMaterials[matName] = mat;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int remapped = RemapFbxModels(createdMaterials);
            int tracksBound = BindRubberTrackToScene(createdMaterials);
            OptimizeSceneCameraAndReflectionProbe(silent: true);
            Debug.Log($"[EmiratesPBRSetup] Created/Updated {createdMaterials.Count} URP 4-channel PBR materials, remapped {remapped} FBX model(s), bound {tracksBound} rubber track floor(s), and configured SMAA + Bowl Reflection Probe.");
            EditorUtility.DisplayDialog(
                "Emirates Stadium PBR Ready",
                $"Created/Updated {createdMaterials.Count} URP PBR materials in:\n{MaterialsFolder}\n\nRemapped {remapped} FBX model(s), bound {tracksBound} EPDM rubber track floor(s), enabled Camera SMAA & Bowl Reflection Probe.",
                "OK");
        }

        [MenuItem("Tools/Emirates Stadium PBR/7. Apply EPDM Rubber Track Material To AthleticTrack_Floor", false, 25)]
        public static void ApplyRubberTrackOnly()
        {
            Shader urpLit = Shader.Find(UrpLitShader);
            if (urpLit == null) return;
            EnsureFolder(MaterialsFolder);
            ConfigureNormalMapImporters();
            AssetDatabase.Refresh();

            var textures = LoadTexturesByName(TexturesFolder);
            string matPath = $"{MaterialsFolder}/Mat_Rubber_Track.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = "Mat_Rubber_Track" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }
            ConfigureMaterial(mat, "Mat_Rubber_Track", textures);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            int bound = BindRubberTrackToScene(new Dictionary<string, Material> { { "Mat_Rubber_Track", mat } });
            EditorUtility.DisplayDialog(
                "EPDM Rubber Track Applied",
                bound > 0
                    ? $"Created/Updated 'Mat_Rubber_Track' (2K 4-Channel EPDM Rubber Granules, Tiling 82x100) and applied it to {bound} track object(s) in the active scene!"
                    : "Created/Updated 'Mat_Rubber_Track', but could not find 'AthleticTrack_Floor' in the active scene. Drag Mat_Rubber_Track onto your track manually.",
                "OK");
        }

        private static int BindRubberTrackToScene(Dictionary<string, Material> matMap)
        {
            if (!matMap.TryGetValue("Mat_Rubber_Track", out Material trackMat) || trackMat == null) return 0;
            int bound = 0;
            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MeshRenderer mr in renderers)
            {
                if (mr == null) continue;
                if (mr.gameObject.name.IndexOf("AthleticTrack", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Undo.RecordObject(mr, "Bind EPDM Rubber Track Material");
                    mr.sharedMaterial = trackMat;
                    EditorUtility.SetDirty(mr);
                    bound++;
                }
            }
            return bound;
        }

        [MenuItem("Tools/Emirates Stadium PBR/4. Optimize Scene Camera (SMAA) & Bowl Reflection Probe", false, 4)]
        public static void MenuOptimizeScene()
        {
            OptimizeSceneCameraAndReflectionProbe(silent: false);
        }

        private static void OptimizeSceneCameraAndReflectionProbe(bool silent)
        {
            // 1. Enable URP SMAA High Anti-Aliasing on Main Camera to eliminate distant seat/truss shimmering
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    Undo.RecordObject(camData, "Enable Emirates Camera SMAA");
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                    EditorUtility.SetDirty(camData);
                }
            }

            // 2. Ensure a full-stadium Box-Projected Reflection Probe sits inside the bowl for authentic glass & metal reflections
            const string probeName = "Emirates_Bowl_ReflectionProbe";
            GameObject probeGo = GameObject.Find(probeName);
            if (probeGo == null)
            {
                probeGo = new GameObject(probeName);
                Undo.RegisterCreatedObjectUndo(probeGo, "Create Emirates Bowl Reflection Probe");
            }
            probeGo.transform.position = new Vector3(0f, 18f, 0f);

            ReflectionProbe probe = probeGo.GetComponent<ReflectionProbe>();
            if (probe == null) probe = Undo.AddComponent<ReflectionProbe>(probeGo);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 512;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = new Vector3(240f, 80f, 280f);
            probe.intensity = 1.05f;
            EditorUtility.SetDirty(probe);

            if (!silent)
            {
                EditorUtility.DisplayDialog(
                    "Scene Lighting & AA Optimized",
                    "Enabled URP SMAA (High) on Main Camera and configured 'Emirates_Bowl_ReflectionProbe' (512px HDR Box-Projected).",
                    "OK");
            }
        }

        [MenuItem("Tools/Emirates Stadium PBR/2. Bind Materials To Selected Object", false, 2)]
        public static void BindMaterialsToSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog("No Selection", "Please select the EmiratesStadium root object in the Hierarchy first.", "OK");
                return;
            }

            var matMap = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (string matName in AllMaterialNames)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{matName}.mat");
                if (m != null) matMap[matName] = m;
            }

            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>(true);
            int boundCount = 0;
            foreach (Renderer r in renderers)
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "").Trim();
                    if (matMap.TryGetValue(cleanName, out Material replacement))
                    {
                        shared[i] = replacement;
                        changed = true;
                        boundCount++;
                    }
                }
                if (changed)
                {
                    Undo.RecordObject(r, "Bind Emirates PBR Materials");
                    r.sharedMaterials = shared;
                    EditorUtility.SetDirty(r);
                }
            }
            Debug.Log($"[EmiratesPBRSetup] Bound {boundCount} material slot(s) on '{selected.name}'.");
        }

        private static void ConfigureMaterial(Material mat, string matName, Dictionary<string, Texture2D> tex)
        {
            SetOpaque(mat);
            mat.DisableKeyword("_EMISSION");
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.DisableKeyword("_NORMALMAP");
            mat.DisableKeyword("_OCCLUSIONMAP");
            mat.SetTexture(BaseMapId, null);
            mat.SetTexture(BumpMapId, null);
            mat.SetTexture(MetallicGlossMapId, null);
            mat.SetTexture(OcclusionMapId, null);
            mat.SetTexture(EmissionMapId, null);
            mat.SetColor(EmissionColorId, Color.black);
            mat.SetFloat(MetallicId, 0f);
            mat.SetFloat(SmoothnessId, 0.45f);
            mat.SetFloat(OcclusionStrengthId, 0.85f);

            switch (matName)
            {
                case "Mat_Seats_Lower":
                    ApplyPbrSet(mat, tex, "seats", Color.white, 1.0f, 0.9f);
                    break;
                case "Mat_Seats_Upper":
                    ApplyPbrSet(mat, tex, "seats", new Color(0.95f, 0.95f, 0.95f, 1f), 1.0f, 0.9f);
                    break;
                case "Mat_Seats_White":
                    mat.SetColor(BaseColorId, new Color(0.94f, 0.95f, 0.97f, 1f));
                    mat.SetFloat(SmoothnessId, 0.58f);
                    break;
                case "Mat_Seats_Mosaic_White":
                    // 4-channel PBR white moulded stadium seat tile sharing exact normal/AO/smoothness with Mat_Seats_Lower!
                    ApplyPbrSet(mat, tex, "seats", Color.white, 1.0f, 0.9f);
                    if (tex.TryGetValue("seats_white_albedo", out var swAlbedo))
                        mat.SetTexture(BaseMapId, swAlbedo);
                    break;
                case "Mat_Perimeter_Wrap":
                    mat.SetColor(BaseColorId, Color.white);
                    mat.SetFloat(SmoothnessId, 0.50f);
                    if (tex.TryGetValue("perimeter_wrap_albedo", out var pwTex))
                        mat.SetTexture(BaseMapId, pwTex);
                    break;
                case "Mat_Concrete":
                    ApplyPbrSet(mat, tex, "concrete", new Color(0.98f, 0.99f, 1.0f, 1f), 0.95f, 0.80f);
                    break;
                case "Mat_Roof_Metal":
                    // Authentic Emirates silver-white trapezoidal acoustic metal decking (4-channel PBR)
                    ApplyPbrSet(mat, tex, "roof_metal", new Color(0.97f, 0.98f, 1.0f, 1f), 1.0f, 0.85f);
                    break;
                case "Mat_Exterior_Facade":
                    ApplyPbrSet(mat, tex, "facade", Color.white, 1.0f, 0.85f);
                    break;
                case "Mat_Steel_Truss":
                    // Authentic Emirates painted silver-white tubular structural steelwork
                    mat.SetColor(BaseColorId, new Color(0.89f, 0.91f, 0.93f, 1f));
                    mat.SetFloat(MetallicId, 0.42f);
                    mat.SetFloat(SmoothnessId, 0.64f);
                    break;
                case "Mat_Glass_Boxes":
                    SetTransparent(mat, doubleSided: true);
                    mat.SetColor(BaseColorId, new Color(0.06f, 0.11f, 0.16f, 0.78f));
                    mat.SetFloat(MetallicId, 0.15f);
                    mat.SetFloat(SmoothnessId, 0.92f);
                    break;
                case "Mat_Roof_Translucent":
                    // Authentic Brett Martin Marlon clear multiwall polycarbonate glazing + aluminum clamping bars (4-channel PBR)
                    // Disable opaque ShadowCaster pass so direct sunlight passes cleanly through the polycarbonate daylight zone
                    // and casts razor-sharp 3D tubular steel Roof_Trusses shadows across the pitch and stands!
                    SetTransparent(mat, doubleSided: true);
                    mat.SetShaderPassEnabled("ShadowCaster", false);
                    ApplyPbrSet(mat, tex, "roof_poly", new Color(0.96f, 0.98f, 1.0f, 0.90f), 0.95f, 0.85f);
                    break;
                case "Mat_Dugout_Glass":
                    SetTransparent(mat, doubleSided: true);
                    mat.SetShaderPassEnabled("ShadowCaster", false);
                    mat.SetColor(BaseColorId, new Color(0.76f, 0.88f, 0.95f, 0.34f));
                    mat.SetFloat(MetallicId, 0.05f);
                    mat.SetFloat(SmoothnessId, 0.95f);
                    break;
                case "Mat_LED_Ribbon":
                    mat.SetColor(BaseColorId, Color.white);
                    mat.SetFloat(SmoothnessId, 0.7f);
                    if (tex.TryGetValue("led_ribbon_albedo", out var ledTex))
                    {
                        mat.SetTexture(BaseMapId, ledTex);
                        mat.SetTexture(EmissionMapId, ledTex);
                    }
                    EnableEmission(mat, new Color(1.4f, 1.4f, 1.4f, 1f));
                    break;
                case "Mat_Scoreboard":
                    mat.SetColor(BaseColorId, Color.white);
                    mat.SetFloat(SmoothnessId, 0.75f);
                    if (tex.TryGetValue("scoreboard_albedo", out var sbTex))
                    {
                        mat.SetTexture(BaseMapId, sbTex);
                        mat.SetTexture(EmissionMapId, sbTex);
                    }
                    EnableEmission(mat, new Color(1.5f, 1.5f, 1.5f, 1f));
                    break;
                case "Mat_Floodlights":
                    mat.SetColor(BaseColorId, Color.white);
                    mat.SetFloat(SmoothnessId, 0.8f);
                    EnableEmission(mat, new Color(2.4f, 2.35f, 2.2f, 1f));
                    break;
                case "Mat_Tunnel_Red":
                    mat.SetColor(BaseColorId, new Color(0.75f, 0.05f, 0.08f, 1f));
                    mat.SetFloat(SmoothnessId, 0.48f);
                    break;
                case "Mat_Tunnel_Dark":
                    mat.SetColor(BaseColorId, new Color(0.08f, 0.08f, 0.09f, 1f));
                    mat.SetFloat(SmoothnessId, 0.25f);
                    break;
                case "Mat_Rubber_Track":
                    // Authentic 2K 4-channel EPDM stadium rubber-granule running track (2.0m tile -> 82x100 on 164x201m floor)
                    ApplyPbrSet(mat, tex, "rubber_track", Color.white, 1.15f, 0.85f);
                    mat.SetTextureScale(BaseMapId, new Vector2(82f, 100f));
                    break;
            }
        }

        private static void ApplyPbrSet(Material mat, Dictionary<string, Texture2D> tex, string prefix,
                                        Color tint, float bumpScale, float aoStrength)
        {
            mat.SetColor(BaseColorId, tint);
            if (tex.TryGetValue($"{prefix}_albedo", out var albedo))
                mat.SetTexture(BaseMapId, albedo);

            if (tex.TryGetValue($"{prefix}_normal", out var normal))
            {
                mat.SetTexture(BumpMapId, normal);
                mat.SetFloat(BumpScaleId, bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (tex.TryGetValue($"{prefix}_ao", out var ao))
            {
                mat.SetTexture(OcclusionMapId, ao);
                mat.SetFloat(OcclusionStrengthId, aoStrength);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }

            if (tex.TryGetValue($"{prefix}_metallic_smoothness", out var ms))
            {
                mat.SetTexture(MetallicGlossMapId, ms);
                mat.SetFloat(SmoothnessId, 1.0f); // Driven by Alpha channel of MetallicGlossMap
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }

        private static void SetOpaque(Material mat)
        {
            mat.SetShaderPassEnabled("ShadowCaster", true);
            mat.SetFloat(SurfaceId, 0f);
            mat.SetFloat(BlendId, 0f);
            mat.SetInt(SrcBlendId, (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt(DstBlendId, (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt(ZWriteId, 1);
            mat.SetInt(CullId, (int)UnityEngine.Rendering.CullMode.Back);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            mat.SetOverrideTag("RenderType", "Opaque");
        }

        private static void SetTransparent(Material mat, bool doubleSided)
        {
            mat.SetShaderPassEnabled("ShadowCaster", true);
            mat.SetFloat(SurfaceId, 1f);
            mat.SetFloat(BlendId, 0f);
            mat.SetInt(SrcBlendId, (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt(DstBlendId, (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt(ZWriteId, 0);
            mat.SetInt(CullId, doubleSided ? (int)UnityEngine.Rendering.CullMode.Off : (int)UnityEngine.Rendering.CullMode.Back);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
        }

        private static void EnableEmission(Material mat, Color hdrColor)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, hdrColor);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        private static void ConfigureNormalMapImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                string fname = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (fname.EndsWith("_normal"))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }
                }
                else if (fname.EndsWith("_ao") || fname.EndsWith("_metallic_smoothness"))
                {
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false; // Linear data texture!
                        dirty = true;
                    }
                }

                if (fname.StartsWith("rubber_track_") && importer.anisoLevel < 8)
                {
                    importer.anisoLevel = 8; // Crisp rubber granules at low grazing camera angles
                    dirty = true;
                }

                if (dirty) importer.SaveAndReimport();
            }
        }

        private static Dictionary<string, Texture2D> LoadTexturesByName(string folder)
        {
            var dict = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (t != null) dict[t.name] = t;
            }
            return dict;
        }

        private static int RemapFbxModels(Dictionary<string, Material> matMap)
        {
            int count = 0;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                // Auto-enable Lightmap UVs (UV2) with tight 2px/1024 margin (~8px on 4096 sheet) to maximize UV2 utilization!
                importer.generateSecondaryUV = true;
                importer.secondaryUVPackMargin = 2f;

                foreach (var kv in matMap)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    importer.AddRemap(id, kv.Value);
                }
                importer.SaveAndReimport();
                count++;
            }
            return count;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
