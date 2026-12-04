#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EmiratesStadiumPBR.Editor
{
    /// <summary>
    /// One-click Photorealistic HDRI Skybox, Progressive GPU Lightmapper, 3D Light Probe Cage,
    /// Multi-Zone Baked HDR Reflection Probes, URP 300m 4-Cascade Shadows + SSAO, and ACES Filmic
    /// Post-Processing setup tailored for Emirates Stadium in Unity 2022.3 LTS (URP 14).
    /// </summary>
    public static class EmiratesPhotorealBakeSetup
    {
        private const string BaseFolder             = "Assets/EmiratesStadium_PBR";
        private const string HdrsFolder             = BaseFolder + "/HDRs";
        private const string DefaultHdrPath         = HdrsFolder + "/symmetrical_garden_02_4k.hdr";
        private const string MaterialsFolder        = BaseFolder + "/Materials";
        private const string ModelsFolder           = BaseFolder + "/Models";
        private const string SettingsFolder         = BaseFolder + "/Settings";
        private const string SkyboxMatPath          = MaterialsFolder + "/Mat_Emirates_HDRI_Skybox.mat";
        private const string LightingSettingsPath   = SettingsFolder + "/Emirates_Photoreal_Lighting.lighting";
        private const string VolumeProfilePath      = SettingsFolder + "/Emirates_Photoreal_VolumeProfile.asset";

        // Target world-space sun azimuth (degrees clockwise from +Z North):
        // 212 deg (South-Southwest) rakes afternoon sunlight diagonally across the pitch,
        // illuminating BOTH the East Stand 32m Giant White Arsenal Cannon Mosaic (+X) AND North Stand (+Z)
        // while throwing dramatic Buro Happold radial steel roof-truss shadows across the pitch & SW bowl!
        private const float TargetSunAzimuthDeg = 212f;

        [MenuItem("Tools/Emirates Stadium PBR/5. Configure Photorealistic HDRI, Post-FX & GPU Bake Settings", false, 20)]
        public static void MenuConfigurePhotorealBake()
        {
            ConfigureAll(startBakeImmediately: false, silent: false);
        }

        [MenuItem("Tools/Emirates Stadium PBR/6. Configure & Start High-Quality GPU Lightmap Bake Now", false, 21)]
        public static void MenuConfigureAndStartBake()
        {
            ConfigureAll(startBakeImmediately: true, silent: false);
        }

        public static void ConfigureAll(bool startBakeImmediately, bool silent)
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(SettingsFolder);

            // 1. Ensure FBX UV2s & translucent roof shadow-pass settings are bake-ready
            EnsureModelUv2AndMaterialsForDaylightBake();

            // 2. Import 4K HDRI at full 4096 BC6H linear quality & create Panoramic HDR Skybox
            Texture2D hdrTex = ConfigureAndLoadHdriTexture(out string usedHdrPath);
            if (hdrTex == null)
            {
                EditorUtility.DisplayDialog(
                    "HDRI Not Found",
                    $"Could not find '{DefaultHdrPath}' (or any .hdr/.exr inside '{HdrsFolder}'). Please check the file path and try again.",
                    "OK");
                return;
            }

            Material skyMat = CreateOrUpdatePanoramicSkybox(hdrTex);
            RenderSettings.skybox = skyMat;

            // 3. Disable any runtime Day/Night switchers ([ExecuteAlways]) so they don't override baked lighting
            DisableConflictingLightingSwitchers();

            // 4. Pixel-accurate GPU Sun-Finder: orient HDRI azimuth to 212 deg & lock Directional Light to exact sun disk
            Vector3 finalSunDir = AlignSkyboxAndFindExactSunDirection(skyMat, TargetSunAzimuthDeg, out float chosenSkyRotation);
            Light sunLight = ConfigureMainDirectionalSunLight(finalSunDir);
            ConfigureSceneEnvironment(skyMat, sunLight);

            // 5. Configure URP Pipeline Asset (HDR Color Grading for ACES, 300m 4-Cascade 4K Soft Shadows, 280m SSAO)
            int urpAssetsUpdated = ConfigureUrpPipelineAndSsao();

            // 6. Configure ACES Filmic Global Volume + enable Post-Processing & SMAA High on Cameras & SceneView
            ConfigureGlobalPostProcessVolume();
            ConfigureCamerasAndSceneView();

            // 7. Apply per-submesh Static GI hierarchy, ScaleInLightmap, 3D LightProbeGroup & Baked HDR Reflection Probes
            int staticMeshesConfigured = ConfigureSceneStaticGiHierarchy();
            int probeCount = BuildStadiumLightProbeCage();
            ConfigureBakedReflectionProbes();

            // 8. Create & assign High-Quality Progressive GPU LightingSettings asset
            LightingSettings ls = CreateOrUpdateLightingSettingsAsset();
            Lightmapping.lightingSettings = ls;
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;

            // Update realtime skybox ambient SH immediately so Scene/Game view already previews HDRI balance before bake
            DynamicGI.UpdateEnvironment();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            float sunElevDeg = Mathf.Asin(Mathf.Clamp(finalSunDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float sunAzimDeg = Mathf.Repeat(Mathf.Atan2(finalSunDir.x, finalSunDir.z) * Mathf.Rad2Deg, 360f);

            Debug.Log(
                $"[EmiratesPhotorealBakeSetup] Configured Photorealistic HDRI & GPU Bake!\n" +
                $"  • HDRI: {usedHdrPath} (4096px BC6H Linear, Skybox Rotation = {chosenSkyRotation:F1}°)\n" +
                $"  • Sun Locked: Elevation = {sunElevDeg:F1}°, Azimuth = {sunAzimDeg:F1}° (Mixed, 5650K, Intensity 2.6)\n" +
                $"  • Static GI Renderers: {staticMeshesConfigured}, 3D Light Probes: {probeCount}, URP Assets Tuned: {urpAssetsUpdated}\n" +
                $"  • Lightmapper: Progressive GPU | Baked Indirect + Directional | Res 8.0 (~7-9x 2048 BC6H HQ HDR Lightmaps) | 4 Bounces | 512 Indirect Samples | 3.5m AO");

            if (startBakeImmediately)
            {
                bool started = Lightmapping.BakeAsync();
                if (!silent)
                {
                    EditorUtility.DisplayDialog(
                        started ? "GPU Lightmap Bake Started" : "Photoreal Setup Complete",
                        started
                            ? $"All HDRI, ACES Post-Processing, Reflection Probes, and Progressive GPU settings are configured, and asynchronous GPU baking has started!\n\n" +
                              $"• HDRI: {Path.GetFileName(usedHdrPath)} (Sun Elev {sunElevDeg:F1}°, Azimuth {sunAzimDeg:F1}°)\n" +
                              $"• Watch progress in the bottom-right corner of Unity Editor (typically ~1–4 minutes on GPU).\n" +
                              $"• Save the scene (Ctrl+S) once the bake completes."
                            : "All settings are configured. Open 'Window -> Rendering -> Lighting' and click 'Generate Lighting' to start baking.",
                        "OK");
                }
            }
            else if (!silent)
            {
                EditorUtility.DisplayDialog(
                    "Photorealistic HDRI & GPU Bake Ready",
                    $"Successfully configured photorealistic lighting for Emirates Stadium:\n\n" +
                    $"1. HDRI Skybox: {Path.GetFileName(usedHdrPath)} (Full 4K BC6H, Skybox Rotation {chosenSkyRotation:F1}°)\n" +
                    $"2. Exact Sun Lock: Elev {sunElevDeg:F1}°, Azimuth {sunAzimDeg:F1}° (5650K, Mixed Shadows)\n" +
                    $"3. URP Upgraded: HDR Grading ON, 300m 4-Cascade 4K Soft Shadows, 280m SSAO\n" +
                    $"4. Post-Processing: ACES Filmic Tonemapping + HDR Specular Bloom + SMAA High\n" +
                    $"5. GPU Bake Ready: Progressive GPU, Res 8.0 (~7–9 Dedicated 2048px HQ HDR Lightmaps), 4 Bounces, 512 Samples, 3.5m AO, {probeCount} Light Probes & 5 HDR Reflection Probes.\n\n" +
                    $"Next: Click 'Tools -> Emirates Stadium PBR -> 6. Configure & Start High-Quality GPU Lightmap Bake Now' (or click 'Generate Lighting' in Window -> Rendering -> Lighting)!",
                    "OK");
            }
        }

        // -------------------------------------------------------------------------
        // 1. Model UV2 & Daylight Material Hygiene
        // -------------------------------------------------------------------------
        private static void EnsureModelUv2AndMaterialsForDaylightBake()
        {
            // Ensure all stadium FBX models have clean Lightmap UV2 enabled
            if (AssetDatabase.IsValidFolder(ModelsFolder))
            {
                string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
                foreach (string guid in modelGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.Contains("EmiratesStadium_v10")) continue;
                    ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (mi == null) continue;

                    bool dirty = false;
                    if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; dirty = true; }
                    // Pack margin 2 (on 1024 ref = ~8px on a full 4096 sheet) maximizes usable UV2 area per sub-object!
                    if (Mathf.Abs(mi.secondaryUVPackMargin - 2f) > 0.4f) { mi.secondaryUVPackMargin = 2f; dirty = true; }
                    if (dirty) mi.SaveAndReimport();
                }
            }

            // Ensure translucent polycarbonate roof & dugout glass let direct sunlight pass through to Roof_Trusses
            DisableOpaqueShadowCasterOnMat("Mat_Roof_Translucent");
            DisableOpaqueShadowCasterOnMat("Mat_Dugout_Glass");

            // Daytime realism: switch OFF canopy floodlight bulbs during sunny afternoon & prevent sponsor LEDs from bleeding neon GI onto concrete
            Material floodMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Floodlights.mat");
            if (floodMat != null)
            {
                floodMat.DisableKeyword("_EMISSION");
                floodMat.SetColor("_EmissionColor", Color.black);
                floodMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                EditorUtility.SetDirty(floodMat);
            }

            foreach (string selfLit in new[] { "Mat_LED_Ribbon", "Mat_Scoreboard" })
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{selfLit}.mat");
                if (m != null)
                {
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    EditorUtility.SetDirty(m);
                }
            }
        }

        private static void DisableOpaqueShadowCasterOnMat(string matName)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{matName}.mat");
            if (m != null)
            {
                m.SetShaderPassEnabled("ShadowCaster", false);
                EditorUtility.SetDirty(m);
            }
        }

        // -------------------------------------------------------------------------
        // 2. HDRI Import (Full 4096px BC6H Linear) & Panoramic Skybox Material
        // -------------------------------------------------------------------------
        private static Texture2D ConfigureAndLoadHdriTexture(out string hdrPath)
        {
            hdrPath = DefaultHdrPath;
            if (!File.Exists(hdrPath) && AssetDatabase.IsValidFolder(HdrsFolder))
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture", new[] { HdrsFolder });
                foreach (string g in guids)
                {
                    string candidate = AssetDatabase.GUIDToAssetPath(g);
                    string ext = Path.GetExtension(candidate).ToLowerInvariant();
                    if (ext == ".hdr" || ext == ".exr")
                    {
                        hdrPath = candidate;
                        break;
                    }
                }
            }

            TextureImporter importer = AssetImporter.GetAtPath(hdrPath) as TextureImporter;
            if (importer == null) return null;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.textureShape != TextureImporterShape.Texture2D) { importer.textureShape = TextureImporterShape.Texture2D; changed = true; }
            if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.wrapModeU != TextureWrapMode.Repeat) { importer.wrapModeU = TextureWrapMode.Repeat; changed = true; }
            if (importer.wrapModeV != TextureWrapMode.Clamp) { importer.wrapModeV = TextureWrapMode.Clamp; changed = true; }
            if (importer.anisoLevel != 4) { importer.anisoLevel = 4; changed = true; }
            if (importer.maxTextureSize < 4096) { importer.maxTextureSize = 4096; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }

            TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings("Standalone");
            if (standalone != null && standalone.overridden)
            {
                if (standalone.maxTextureSize < 4096 || standalone.textureCompression != TextureImporterCompression.CompressedHQ)
                {
                    standalone.maxTextureSize = 4096;
                    standalone.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.SetPlatformTextureSettings(standalone);
                    changed = true;
                }
            }

            if (changed) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(hdrPath);
        }

        private static Material CreateOrUpdatePanoramicSkybox(Texture2D hdrTex)
        {
            Shader skyShader = Shader.Find("Skybox/Panoramic");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, SkyboxMatPath);
            }
            else if (skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }

            // Neutral 1.0x tint in Unity's Skybox shaders is (0.5, 0.5, 0.5, 0.5) due to unity_ColorSpaceDouble!
            if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.0f);
            if (skyMat.HasProperty("_MainTex")) skyMat.SetTexture("_MainTex", hdrTex);
            if (skyMat.HasProperty("_Mapping")) skyMat.SetFloat("_Mapping", 1f); // Latitude-Longitude Layout
            if (skyMat.HasProperty("_ImageType")) skyMat.SetFloat("_ImageType", 0f); // 360 Degrees
            skyMat.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");

            EditorUtility.SetDirty(skyMat);
            return skyMat;
        }

        // -------------------------------------------------------------------------
        // 3. GPU Skybox Sun-Finder (Zero Axis-Flip Ambiguity!)
        // -------------------------------------------------------------------------
        private static Vector3 AlignSkyboxAndFindExactSunDirection(Material skyMat, float targetAzimuthDeg, out float bestRotation)
        {
            skyMat.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = skyMat;
            Vector3 dirAtZero = SampleBrightestSkyDirection(skyMat);

            float azZero = Mathf.Repeat(Mathf.Atan2(dirAtZero.x, dirAtZero.z) * Mathf.Rad2Deg, 360f);

            // Test both clockwise and counter-clockwise rotation candidates directly on the GPU skybox
            // so we never depend on shader-internal rotation sign!
            float candA = Mathf.Repeat(azZero - targetAzimuthDeg, 360f);
            float candB = Mathf.Repeat(targetAzimuthDeg - azZero, 360f);

            skyMat.SetFloat("_Rotation", candA);
            Vector3 dirA = SampleBrightestSkyDirection(skyMat);
            float errA = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(dirA.x, dirA.z) * Mathf.Rad2Deg, targetAzimuthDeg));

            skyMat.SetFloat("_Rotation", candB);
            Vector3 dirB = SampleBrightestSkyDirection(skyMat);
            float errB = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(dirB.x, dirB.z) * Mathf.Rad2Deg, targetAzimuthDeg));

            if (errA <= errB)
            {
                bestRotation = candA;
                skyMat.SetFloat("_Rotation", bestRotation);
                EditorUtility.SetDirty(skyMat);
                return RefineExactOpticalAxisSunDir(dirA);
            }
            else
            {
                bestRotation = candB;
                skyMat.SetFloat("_Rotation", bestRotation);
                EditorUtility.SetDirty(skyMat);
                return RefineExactOpticalAxisSunDir(dirB);
            }
        }

        private static Vector3 SampleBrightestSkyDirection(Material skyMat)
        {
            RenderSettings.skybox = skyMat;
            GameObject camGo = new GameObject("__EmiratesSkyProbeCam") { hideFlags = HideFlags.HideAndDontSave };
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = 0;
            cam.fieldOfView = 90f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.allowHDR = true;
            cam.allowMSAA = false;

            const int res = 64;
            RenderTexture rt = RenderTexture.GetTemporary(res, res, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Texture2D readTex = new Texture2D(res, res, TextureFormat.RGBAFloat, false, true);
            RenderTexture prev = RenderTexture.active;

            // 5 upper-hemisphere views (+Z, +X, -Z, -X, +Y) cover 100% of the sky dome cleanly
            Quaternion[] views =
            {
                Quaternion.LookRotation(Vector3.forward, Vector3.up),
                Quaternion.LookRotation(Vector3.right,   Vector3.up),
                Quaternion.LookRotation(Vector3.back,    Vector3.up),
                Quaternion.LookRotation(Vector3.left,    Vector3.up),
                Quaternion.LookRotation(Vector3.up,      Vector3.back),
            };

            Vector3 bestDir = new Vector3(-0.45f, 0.58f, -0.68f).normalized;
            float maxLum = -1f;

            try
            {
                cam.targetTexture = rt;
                foreach (Quaternion q in views)
                {
                    camGo.transform.SetPositionAndRotation(Vector3.zero, q);
                    cam.Render();
                    RenderTexture.active = rt;
                    readTex.ReadPixels(new Rect(0, 0, res, res), 0, 0);

                    Color[] px = readTex.GetPixels();
                    for (int y = 0; y < res; y++)
                    {
                        float vy = (y + 0.5f) / res;
                        for (int x = 0; x < res; x++)
                        {
                            Color c = px[y * res + x];
                            float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                            if (lum <= maxLum) continue;

                            float vx = (x + 0.5f) / res;
                            Vector3 worldRay = (cam.ViewportToWorldPoint(new Vector3(vx, vy, 10f)) - camGo.transform.position).normalized;
                            // Ignore ground below +5 deg elevation
                            if (worldRay.y < 0.087f) continue;

                            maxLum = lum;
                            bestDir = worldRay;
                        }
                    }
                }
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readTex);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            return bestDir;
        }

        private static Vector3 RefineExactOpticalAxisSunDir(Vector3 coarseDir)
        {
            // Narrow 14-degree telephoto pass centered on coarseDir for sub-0.05-degree sun centroid lock
            GameObject camGo = new GameObject("__EmiratesSunRefineCam") { hideFlags = HideFlags.HideAndDontSave };
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = 0;
            cam.fieldOfView = 14f;
            cam.allowHDR = true;
            cam.allowMSAA = false;

            const int res = 64;
            RenderTexture rt = RenderTexture.GetTemporary(res, res, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Texture2D readTex = new Texture2D(res, res, TextureFormat.RGBAFloat, false, true);
            RenderTexture prev = RenderTexture.active;

            Vector3 refined = coarseDir;
            try
            {
                cam.targetTexture = rt;
                camGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(coarseDir, Vector3.up));
                cam.Render();
                RenderTexture.active = rt;
                readTex.ReadPixels(new Rect(0, 0, res, res), 0, 0);
                Color[] px = readTex.GetPixels();

                float maxL = 0f;
                for (int i = 0; i < px.Length; i++)
                {
                    float l = 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
                    if (l > maxL) maxL = l;
                }

                if (maxL > 0.01f)
                {
                    float thresh = maxL * 0.40f;
                    Vector3 accum = Vector3.zero;
                    float wSum = 0f;
                    for (int y = 0; y < res; y++)
                    {
                        float vy = (y + 0.5f) / res;
                        for (int x = 0; x < res; x++)
                        {
                            Color c = px[y * res + x];
                            float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                            if (l < thresh) continue;
                            float w = l - thresh * 0.85f;
                            float vx = (x + 0.5f) / res;
                            Vector3 ray = (cam.ViewportToWorldPoint(new Vector3(vx, vy, 10f)) - camGo.transform.position).normalized;
                            accum += ray * w;
                            wSum += w;
                        }
                    }
                    if (wSum > 0f && accum.sqrMagnitude > 1e-6f)
                        refined = accum.normalized;
                }
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readTex);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            return refined;
        }

        // -------------------------------------------------------------------------
        // 4. Directional Sun Light & Environment Settings
        // -------------------------------------------------------------------------
        private static void DisableConflictingLightingSwitchers()
        {
            var switchers = UnityEngine.Object.FindObjectsByType<EmiratesLightingSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var sw in switchers)
            {
                if (sw != null && sw.enabled)
                {
                    Undo.RecordObject(sw, "Disable EmiratesLightingSwitcher for Baked HDRI");
                    sw.enabled = false;
                    EditorUtility.SetDirty(sw);
                }
            }
        }

        private static Light ConfigureMainDirectionalSunLight(Vector3 dirToSunWorld)
        {
            Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Light sun = RenderSettings.sun;

            if (sun == null || sun.type != LightType.Directional)
            {
                foreach (Light l in allLights)
                {
                    if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                    {
                        sun = l;
                        break;
                    }
                }
            }

            if (sun == null)
            {
                GameObject sunGo = new GameObject("Directional Light (HDRI Sun)");
                Undo.RegisterCreatedObjectUndo(sunGo, "Create HDRI Sun Light");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Disable any extra secondary directional fill lights so shadows and GI come strictly from one true sun + HDRI sky
            foreach (Light l in allLights)
            {
                if (l != null && l != sun && l.type == LightType.Directional && l.enabled)
                {
                    Undo.RecordObject(l, "Disable Secondary Directional Light");
                    l.enabled = false;
                    EditorUtility.SetDirty(l);
                }
            }

            Undo.RecordObject(sun.transform, "Align Sun to HDRI");
            Undo.RecordObject(sun, "Configure Photoreal Sun Light");

            sun.gameObject.SetActive(true);
            sun.enabled = true;
            sun.transform.position = new Vector3(0f, 65f, 0f);
            sun.transform.rotation = Quaternion.LookRotation(-dirToSunWorld.normalized, Vector3.up);

            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed; // Crisp 4-cascade realtime shadows + rich GPU-baked multi-bounce indirect GI!
            sun.useColorTemperature = true;
            sun.colorTemperature = 5650f;                  // Natural crisp sunny afternoon daylight
            sun.color = Color.white;
            sun.intensity = 2.6f;                          // Calibrated for URP Linear Light Intensity + ACES HDR Tonemapping
            sun.bounceIntensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1.0f;                     // True shadow fill comes naturally from HDRI Skybox GI!
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            var urpLight = sun.GetUniversalAdditionalLightData();
            if (urpLight != null)
            {
                Undo.RecordObject(urpLight, "Configure URP Sun Shadow Settings");
                urpLight.usePipelineSettings = false; // Use tight custom shadow bias (0.04 / 0.35) so 20cm steps & handrails keep crisp contact shadows!
                urpLight.softShadowQuality = SoftShadowQuality.High;
                EditorUtility.SetDirty(urpLight);
            }

            EditorUtility.SetDirty(sun);
            return sun;
        }

        private static void ConfigureSceneEnvironment(Material skyMat, Light sunLight)
        {
            RenderSettings.skybox = skyMat;
            RenderSettings.sun = sunLight;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 512;
            RenderSettings.reflectionIntensity = 1.0f;
            RenderSettings.reflectionBounces = 2;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.74f, 0.82f, 0.92f, 1f);
            RenderSettings.fogDensity = 0.00045f; // Subtle real-world London atmospheric aerial perspective across 250m bowl
        }

        // -------------------------------------------------------------------------
        // 5. URP Pipeline Asset (HDR Grading, 300m 4-Cascade 4K Shadows, 280m SSAO)
        // -------------------------------------------------------------------------
        private static int ConfigureUrpPipelineAndSsao()
        {
            var urpAssets = new HashSet<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset gp) urpAssets.Add(gp);
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset qp) urpAssets.Add(qp);

            UniversalRenderPipelineAsset hf = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/URP-HighFidelity.asset");
            if (hf != null) urpAssets.Add(hf);

            int count = 0;
            foreach (UniversalRenderPipelineAsset asset in urpAssets)
            {
                if (asset == null) continue;
                SerializedObject so = new SerializedObject(asset);

                SetBool(so, "m_SupportsHDR", true);
                SetInt(so, "m_HDRColorBufferPrecision", 0);
                SetInt(so, "m_MainLightShadowmapResolution", 4096);
                SetFloat(so, "m_ShadowDistance", 300f); // Covers full 245x210m stadium bowl & exterior colonnade!
                SetInt(so, "m_ShadowCascadeCount", 4);
                SetVector3(so, "m_Cascade4Split", new Vector3(0.05f, 0.15f, 0.42f));
                SetFloat(so, "m_CascadeBorder", 0.1f);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetInt(so, "m_SoftShadowQuality", (int)SoftShadowQuality.High); // High quality soft shadows
                SetInt(so, "m_ColorGradingMode", 1);   // HighDynamicRange (mandatory for true ACES Filmic Tonemapping!)
                SetInt(so, "m_ColorGradingLutSize", 32);
                SetBool(so, "m_ReflectionProbeBlending", true);
                SetBool(so, "m_ReflectionProbeBoxProjection", true);

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                count++;

                // Tune SSAO Renderer Feature on all linked RendererData assets
                SerializedProperty rendererList = so.FindProperty("m_RendererDataList");
                if (rendererList != null && rendererList.isArray)
                {
                    for (int i = 0; i < rendererList.arraySize; i++)
                    {
                        UnityEngine.Object rdObj = rendererList.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (rdObj == null) continue;
                        TuneRendererSsao(rdObj);
                    }
                }
            }
            return count;
        }

        private static void TuneRendererSsao(UnityEngine.Object rendererDataObj)
        {
            SerializedObject rdSo = new SerializedObject(rendererDataObj);
            SetBool(rdSo, "m_ShadowTransparentReceive", true);
            rdSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rendererDataObj);

            SerializedProperty features = rdSo.FindProperty("m_RendererFeatures");
            if (features == null || !features.isArray) return;

            for (int i = 0; i < features.arraySize; i++)
            {
                UnityEngine.Object feat = features.GetArrayElementAtIndex(i).objectReferenceValue;
                if (feat == null) continue;
                string typeName = feat.GetType().Name;
                if (!typeName.Contains("AmbientOcclusion") && !feat.name.Contains("SSAO")) continue;

                SerializedObject fSo = new SerializedObject(feat);
                SetBool(fSo, "m_Active", true);
                SetBool(fSo, "m_Settings.Downsample", false);
                SetBool(fSo, "m_Settings.AfterOpaque", false); // Applies AO physically to ambient GI instead of darkening direct sun!
                SetFloat(fSo, "m_Settings.Intensity", 0.65f);
                SetFloat(fSo, "m_Settings.DirectLightingStrength", 0.18f);
                SetFloat(fSo, "m_Settings.Radius", 0.30f);
                SetInt(fSo, "m_Settings.Samples", 2);          // High quality sample count
                SetFloat(fSo, "m_Settings.Falloff", 280f);     // Full-stadium SSAO reach (up from default 100m!)
                fSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(feat);
            }
        }

        // -------------------------------------------------------------------------
        // 6. Broadcast ACES Filmic Global Post-Processing Volume & Camera Setup
        // -------------------------------------------------------------------------
        private static void ConfigureGlobalPostProcessVolume()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // 1. ACES Filmic Tonemapping (prevents blown-out white aluminum roof & concrete highlights!)
            var tonemap = GetOrAddVolumeOverride<Tonemapping>(profile);
            tonemap.mode.Override(TonemappingMode.ACES);

            // 2. Broadcast Camera Exposure & Micro-Contrast
            var colorAdj = GetOrAddVolumeOverride<ColorAdjustments>(profile);
            colorAdj.postExposure.Override(0.08f);
            colorAdj.contrast.Override(7f);
            colorAdj.saturation.Override(4f);

            // 3. Natural Afternoon White Balance
            var wb = GetOrAddVolumeOverride<WhiteBalance>(profile);
            wb.temperature.Override(2f);
            wb.tint.Override(0f);

            // 4. Subtle Cinema Lift/Gamma/Gain (cool sky shadow tint + clean warm highlights)
            var smh = GetOrAddVolumeOverride<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.99f, 1.00f, 1.03f, 0.0f));
            smh.midtones.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.0f));
            smh.highlights.Override(new Vector4(1.01f, 1.00f, 0.99f, 0.0f));

            // 5. High-Threshold Specular HDR Bloom (glints only on glass/steel sun highlights & LED boards)
            var bloom = GetOrAddVolumeOverride<Bloom>(profile);
            bloom.threshold.Override(1.18f);
            bloom.intensity.Override(0.20f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(true);

            // 6. Subtle Broadcast Optical Vignette
            var vignette = GetOrAddVolumeOverride<Vignette>(profile);
            vignette.intensity.Override(0.13f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);

            const string volName = "Emirates_Photoreal_GlobalVolume";
            GameObject volGo = GameObject.Find(volName);
            if (volGo == null)
            {
                volGo = new GameObject(volName);
                Undo.RegisterCreatedObjectUndo(volGo, "Create Emirates Photoreal Global Volume");
            }

            Volume vol = volGo.GetComponent<Volume>();
            if (vol == null) vol = Undo.AddComponent<Volume>(volGo);
            Undo.RecordObject(vol, "Configure Global Volume");
            vol.isGlobal = true;
            vol.priority = 20f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(vol);
        }

        private static T GetOrAddVolumeOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T comp))
            {
                comp = profile.Add<T>(overrides: false);
                comp.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            comp.active = true;
            return comp;
        }

        private static void ConfigureCamerasAndSceneView()
        {
            Camera[] cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Camera cam in cams)
            {
                if (cam == null) continue;
                cam.allowHDR = true;
                if (cam.farClipPlane < 600f) cam.farClipPlane = 800f;

                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    Undo.RecordObject(camData, "Enable Camera Post-Processing & SMAA");
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                    EditorUtility.SetDirty(camData);
                }
                EditorUtility.SetDirty(cam);
            }

            // Ensure SceneView displays Skybox, Fog, and Post-Processing immediately
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView sv = SceneView.lastActiveSceneView;
                sv.sceneViewState.showSkybox = true;
                sv.sceneViewState.showFog = true;
                sv.sceneViewState.showImageEffects = true;
                sv.Repaint();
            }
        }

        // -------------------------------------------------------------------------
        // 7. Smart Static GI Hierarchy, 3D Light Probe Cage & Baked HDR Probes
        // -------------------------------------------------------------------------
        private static int ConfigureSceneStaticGiHierarchy()
        {
            int count = 0;
            MeshRenderer[] allRenderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (MeshRenderer mr in allRenderers)
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                GameObject go = mr.gameObject;
                string n = go.name;
                string rootName = go.transform.root != null ? go.transform.root.name : "";

                // Skip dynamic gameplay objects (soccer ball, cloth goal nets, corner flags)
                if (n.Contains("Ball") || n.Contains("Goal_") || n.Contains("Net") || n.Contains("Flag"))
                    continue;

                if (rootName.StartsWith("EmiratesStadium", StringComparison.OrdinalIgnoreCase))
                {
                    // High-frequency tubular steelwork, 3D fin-seat arrays & emissive fixtures -> Cast full GI shadows, receive smooth 3D Light Probes!
                    bool useProbes = n.Contains("Roof_Trusses") || n.Contains("Roof_Floodlights") ||
                                     n.Contains("LED_Ribbons")  || n.Contains("Scoreboards") ||
                                     n.Contains("LowerStand_Seats");

                    StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
                    if (!useProbes && !n.Contains("Roof_Canopy"))
                        flags |= StaticEditorFlags.OccluderStatic;

                    GameObjectUtility.SetStaticEditorFlags(go, flags);

                    Undo.RecordObject(mr, "Configure Stadium Renderer GI");
                    if (useProbes)
                    {
                        mr.receiveGI = ReceiveGI.LightProbes;
                        mr.lightProbeUsage = LightProbeUsage.BlendProbes;
                    }
                    else
                    {
                        mr.receiveGI = ReceiveGI.Lightmaps;
                        // Area-normalized ScaleInLightmap at Resolution=8 so EVERY major stadium tier/part
                        // fills ~75%-85% of its OWN dedicated 2048x2048 Lightmap (~7-9 2K Lightmaps total)!
                        float scale = 1.20f;
                        if (n.Contains("Tunnel_And_Dugouts")) scale = 7.50f;
                        else if (n.Contains("LowerStand_Seats") || n.Contains("UpperStand_Seats")) scale = 1.60f;
                        else if (n.Contains("MidTier_ClubAndBoxes")) scale = 1.50f;
                        else if (n.Contains("Roof_Canopy")) scale = 1.25f;
                        else if (n.Contains("LowerStand_Structure")) scale = 1.15f;
                        else if (n.Contains("Exterior_FacadeAndCores")) scale = 1.10f;
                        else if (n.Contains("UpperStand_Structure")) scale = 1.05f;

                        ApplyLightmapRendererSettings(mr, scale);
                    }
                    mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                    EditorUtility.SetDirty(mr);
                    count++;
                }
                else if (rootName.Contains("AdBoard") || n.Contains("AdBoard"))
                {
                    // Procedural Unity LED perimeter ad boards use custom shaders that sample SampleSH(N) (Light Probes),
                    // not Lightmap UV2 -> ContributeGI for ground contact occlusion + BlendProbes to receive green grass bounce!
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

                    Undo.RecordObject(mr, "Configure AdBoard GI");
                    mr.receiveGI = ReceiveGI.LightProbes;
                    mr.lightProbeUsage = LightProbeUsage.BlendProbes;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                    EditorUtility.SetDirty(mr);
                    count++;
                }
                else if (rootName.Contains("Pitch") || n.Contains("Pitch") || n.Contains("Track") || n.Contains("Grass"))
                {
                    // Static pitch & surround track bounce realistic lush green turf & track GI onto the stadium walls & white roof soffit!
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

                    bool usesStandardUrpLit = false;
                    Material sm = mr.sharedMaterial;
                    if (sm != null && sm.shader != null)
                    {
                        string sn = sm.shader.name;
                        usesStandardUrpLit = sn == "Universal Render Pipeline/Lit" || sn == "Universal Render Pipeline/Simple Lit";
                    }

                    MeshFilter mf = go.GetComponent<MeshFilter>();
                    bool hasUv2 = mf != null && mf.sharedMesh != null && (mf.sharedMesh.uv2 != null && mf.sharedMesh.uv2.Length > 0 || mf.sharedMesh.uv != null && mf.sharedMesh.uv.Length > 0);

                    Undo.RecordObject(mr, "Configure Pitch GI");
                    if (usesStandardUrpLit && hasUv2)
                    {
                        mr.receiveGI = ReceiveGI.Lightmaps;
                        ApplyLightmapRendererSettings(mr, 1.40f);
                    }
                    else
                    {
                        mr.receiveGI = ReceiveGI.LightProbes;
                        mr.lightProbeUsage = LightProbeUsage.BlendProbes;
                    }
                    EditorUtility.SetDirty(mr);
                    count++;
                }
            }

            return count;
        }

        private static void ApplyLightmapRendererSettings(MeshRenderer mr, float scaleInLightmap)
        {
            SerializedObject so = new SerializedObject(mr);
            SetFloat(so, "m_ScaleInLightmap", scaleInLightmap);
            SetBool(so, "m_StitchLightmapSeams", true);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int BuildStadiumLightProbeCage()
        {
            const string groupName = "Emirates_Stadium_LightProbeGroup";
            GameObject go = GameObject.Find(groupName);
            if (go == null)
            {
                go = new GameObject(groupName);
                Undo.RegisterCreatedObjectUndo(go, "Create Emirates Light Probe Group");
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            LightProbeGroup lpg = go.GetComponent<LightProbeGroup>();
            if (lpg == null) lpg = Undo.AddComponent<LightProbeGroup>(go);

            var pts = new List<Vector3>(240);

            // 1. Pitch & Touchline 2-Layer Grid (for players, ball, goal nets, dugouts, perimeter LED ad boards)
            float[] xs = { -38f, -19f, 0f, 19f, 38f };
            float[] zs = { -56f, -28f, 0f, 28f, 56f };
            foreach (float x in xs)
            {
                foreach (float z in zs)
                {
                    pts.Add(new Vector3(x, 0.55f, z)); // Low grass-bounce probe layer (captures lush green turf bounce onto ad boards!)
                    pts.Add(new Vector3(x, 3.80f, z));
                }
            }

            // 2. West Player Tunnel & Technical Area Probes
            pts.Add(new Vector3(-49f, 1.6f, 0f));
            pts.Add(new Vector3(-54f, 1.6f, 0f));
            pts.Add(new Vector3(-45f, 1.6f, -12f));
            pts.Add(new Vector3(-45f, 1.6f,  12f));

            // 3. Concentric Stadium Bowl, Roof Space-Trusses & Exterior Colonnade Rings (16 azimuths)
            // Note: Blender (X, Y) -> Unity (X, Z), with rx along X (East-West) and rz along Z (North-South)
            const int nAz = 16;
            for (int i = 0; i < nAz; i++)
            {
                float t = 2f * Mathf.PI * i / nAz;
                float ct = Mathf.Cos(t);
                float st = Mathf.Sin(t);

                // Lower Stand bowl & concourse
                pts.Add(new Vector3(ct * 56f,  5.8f, st * 74f));
                // Middle Tier VIP Box front & LED Ribbon zone
                pts.Add(new Vector3(ct * 66f, 15.0f, st * 84f));
                // Upper Stand bowl
                pts.Add(new Vector3(ct * 78f, 28.5f, st * 96f));
                // Roof Tubular Space-Truss & Scoreboard zone (illuminates Roof_Trusses with sky + green/red upward bounce!)
                pts.Add(new Vector3(ct * 68f, 38.0f, st * 86f));
                pts.Add(new Vector3(ct * 88f, 41.5f, st * 106f));
                // Exterior 2nd-floor cantilevered colonnade soffit (y = 3.2m shaded walkway) & outer plaza (y = 11m)
                pts.Add(new Vector3(ct * 99f,  3.2f, st * 116f));
                pts.Add(new Vector3(ct * 112f, 11.0f, st * 129f));
            }

            Undo.RecordObject(lpg, "Populate Stadium Light Probe Positions");
            lpg.probePositions = pts.ToArray();
            EditorUtility.SetDirty(lpg);
            return pts.Count;
        }

        private static void ConfigureBakedReflectionProbes()
        {
            // 1. Primary 1024px HDR Box-Projected Bowl Reflection Probe (captures lightmapped red stands, green pitch & HDRI sky!)
            ConfigureSingleBakedProbe(
                "Emirates_Bowl_ReflectionProbe",
                pos: new Vector3(0f, 18f, 0f),
                size: new Vector3(235f, 85f, 275f),
                resolution: 1024,
                importance: 2);

            // 2. Four Cardinal Exterior Plaza Reflection Probes (512px HDR Box-Projected so exterior curved glass reflects colonnade & sky cleanly)
            ConfigureSingleBakedProbe("Emirates_Exterior_Probe_East",  new Vector3( 116f, 15f,    0f), new Vector3(65f, 65f, 220f), 512, 1);
            ConfigureSingleBakedProbe("Emirates_Exterior_Probe_West",  new Vector3(-116f, 15f,    0f), new Vector3(65f, 65f, 220f), 512, 1);
            ConfigureSingleBakedProbe("Emirates_Exterior_Probe_North", new Vector3(   0f, 15f,  134f), new Vector3(200f, 65f, 65f), 512, 1);
            ConfigureSingleBakedProbe("Emirates_Exterior_Probe_South", new Vector3(   0f, 15f, -134f), new Vector3(200f, 65f, 65f), 512, 1);
        }

        private static void ConfigureSingleBakedProbe(string name, Vector3 pos, Vector3 size, int resolution, int importance)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            }
            go.transform.position = pos;

            ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
            if (probe == null) probe = Undo.AddComponent<ReflectionProbe>(go);

            Undo.RecordObject(probe, $"Configure {name}");
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = resolution;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = size;
            probe.center = Vector3.zero;
            probe.intensity = 1.0f;
            probe.importance = importance;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 600f;
            EditorUtility.SetDirty(probe);
        }

        // -------------------------------------------------------------------------
        // 8. High-Quality Progressive GPU LightingSettings Asset
        // -------------------------------------------------------------------------
        private static LightingSettings CreateOrUpdateLightingSettingsAsset()
        {
            LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = "Emirates_Photoreal_Lighting" };
                AssetDatabase.CreateAsset(ls, LightingSettingsPath);
            }

            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly; // Displayed as "Baked Indirect" in Unity Inspector!
            ls.directionalityMode = LightmapsMode.CombinedDirectional; // Normal maps react to bounced GI direction!

            // Multi-Atlas Fast High-Precision: Resolution = 8.0 + per-tier ScaleInLightmap allocates ~7-9 dedicated 2048x2048 HDR Lightmaps!
            ls.lightmapResolution = 8.0f;
            ls.lightmapMaxSize = 2048;
            ls.lightmapPadding = 2;

            // Rich 4-bounce GI with AI Denoising & Environment MIS (mandatory for sharp 4K HDRI sun!)
            ls.maxBounces = 4;
            ls.indirectScale = 1.12f;
            ls.albedoBoost = 1.05f;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 512;
            ls.environmentSampleCount = 256;
            ls.environmentImportanceSampling = true;
            ls.lightProbeSampleCountMultiplier = 4f;
            ls.filteringMode = LightingSettings.FilterMode.Auto;

            // Stadium-scale 3.5m Baked Ambient Occlusion (deep soft shading under roof overhang, MidTier soffit & colonnade)
            ls.ao = true;
            ls.aoMaxDistance = 3.5f;
            ls.aoExponentIndirect = 1.15f;
            ls.aoExponentDirect = 0.22f;

            // Use HighQuality BC6H GPU HDR compression so 8x 4096 Directional Lightmaps stay crisp (~250MB VRAM instead of 2.2GB)
            SerializedObject so = new SerializedObject(ls);
            SetInt(so, "m_LightmapCompression", 3); // LightmapCompression.HighQuality (BC6H HDR)
            SetBool(so, "m_TextureCompression", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(ls);
            return ls;
        }

        // -------------------------------------------------------------------------
        // SerializedProperty & Folder Helpers
        // -------------------------------------------------------------------------
        private static void SetBool(SerializedObject so, string propPath, bool val)
        {
            SerializedProperty p = so.FindProperty(propPath);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = val;
        }

        private static void SetInt(SerializedObject so, string propPath, int val)
        {
            SerializedProperty p = so.FindProperty(propPath);
            if (p != null && p.propertyType == SerializedPropertyType.Integer) p.intValue = val;
        }

        private static void SetFloat(SerializedObject so, string propPath, float val)
        {
            SerializedProperty p = so.FindProperty(propPath);
            if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = val;
        }

        private static void SetVector3(SerializedObject so, string propPath, Vector3 val)
        {
            SerializedProperty p = so.FindProperty(propPath);
            if (p != null && p.propertyType == SerializedPropertyType.Vector3) p.vector3Value = val;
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
