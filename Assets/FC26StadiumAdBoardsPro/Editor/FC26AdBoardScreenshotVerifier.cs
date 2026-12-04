using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FC26StadiumAdBoardsPro.EditorTools
{
    /// <summary>
    /// Live-Editor zero-CLI multi-angle screenshot verifier & Edit-Mode live animation driver
    /// for FC26 Stadium Perimeter LED Ad-Boards.
    /// </summary>
    [InitializeOnLoad]
    public static class FC26AdBoardScreenshotVerifier
    {
        public const string OutputFolder = "Logs/FC26_AdBoard_Screenshots";
        public const string TriggerFile = "Temp/fc26_adboard_capture_trigger.txt";
        private const string AtlasPath = "Assets/FC26StadiumAdBoardsPro/Runtime/Textures/T_FC26_LEDSponsorAtlas.png";
        private const string PrefabPath = "Assets/FC26StadiumAdBoardsPro/Prefabs/P_FC26_StadiumPerimeterAdBoards.prefab";

        private static readonly int PropUseCustomTime = Shader.PropertyToID("_FC26_LED_UseCustomTime");
        private static readonly int PropCustomTimeSec = Shader.PropertyToID("_FC26_LED_CustomTimeSeconds");

        private static double _nextPollTime;
        private static double _nextPreviewTick;
        private static bool _checkedAssetsOnce;
        private static FC26StadiumAdBoardController _cachedCtrl;
        private static double _nextCtrlLookup;

        static FC26AdBoardScreenshotVerifier()
        {
            EditorApplication.update -= OnEditorTick;
            EditorApplication.update += OnEditorTick;
        }

        private static void EnsureAssetsUpgradedOnce()
        {
            if (_checkedAssetsOnce) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            _checkedAssetsOnce = true;

            var imp = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (imp != null && (imp.alphaIsTransparency || imp.alphaSource != TextureImporterAlphaSource.FromInput))
            {
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;
                imp.SaveAndReimport();
            }

            // Also ensure saved prefab asset on disk reflects v6 calm scroll defaults if present
            var prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefabGo != null)
            {
                var pCtrl = prefabGo.GetComponent<FC26StadiumAdBoardController>();
                if (pCtrl != null && (pCtrl.atlasRowCount < 6 || pCtrl.scrollDuration < 0.1f))
                {
                    pCtrl.atlasRowCount = 6;
                    pCtrl.transitionStyle = FC26LEDTransitionStyle.AutoDirectorCycle;
                    pCtrl.horizontalScrollSpeed = 0.038f;
                    pCtrl.scrollDuration = 4.2f;
                    pCtrl.staticHoldDuration = 0.0f;
                    pCtrl.transitionDuration = 1.35f;
                    pCtrl.SyncMaterialProperties();
                    EditorUtility.SetDirty(pCtrl);
                }
            }
        }

        private static void OnEditorTick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            EnsureAssetsUpgradedOnce();

            double now = EditorApplication.timeSinceStartup;

            // 1. Live Edit-Mode Scene/Game View animation preview (~30 fps) when not in Play Mode
            if (!EditorApplication.isPlaying && now >= _nextPreviewTick)
            {
                _nextPreviewTick = now + 0.033;
                if (_cachedCtrl == null && now >= _nextCtrlLookup)
                {
                    _nextCtrlLookup = now + 1.5;
                    _cachedCtrl = UnityEngine.Object.FindObjectOfType<FC26StadiumAdBoardController>();
                }

                if (_cachedCtrl != null && _cachedCtrl.isActiveAndEnabled && _cachedCtrl.previewAnimationInEditMode)
                {
                    Shader.SetGlobalFloat(PropUseCustomTime, 1.0f);
                    Shader.SetGlobalFloat(PropCustomTimeSec, (float)now);
                    SceneView.RepaintAll();
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                }
                else
                {
                    Shader.SetGlobalFloat(PropUseCustomTime, 0.0f);
                }
            }

            // 2. Poll external screenshot verification trigger
            if (now < _nextPollTime) return;
            _nextPollTime = now + 0.5;

            string triggerPath = Path.Combine(Directory.GetCurrentDirectory(), TriggerFile);
            if (File.Exists(triggerPath))
            {
                try { File.Delete(triggerPath); } catch { }
                CaptureVerificationAngles();
            }
        }

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Capture 6-Angle LED Verification Screenshots", priority = 20)]
        public static void CaptureMenu()
        {
            CaptureVerificationAngles();
        }

        public static void CaptureVerificationAngles()
        {
            EnsureAssetsUpgradedOnce();

            var boards = UnityEngine.Object.FindObjectOfType<FC26StadiumAdBoardController>();
            if (boards == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                if (activeScene.isDirty)
                {
                    FC26AdBoardSetupWizardWindow.SpawnAdBoardsIntoCurrentScene();
                }
                else
                {
                    FC26AdBoardSetupWizardWindow.BuildStadiumAdBoardsDemoScene();
                }
                boards = UnityEngine.Object.FindObjectOfType<FC26StadiumAdBoardController>();
            }

            if (boards == null)
            {
                Debug.LogError("[FC26AdBoardVerifier] Could not find or build FC26StadiumAdBoardController.");
                return;
            }

            Scene curScene = SceneManager.GetActiveScene();
            if (!curScene.isDirty && curScene.path == FC26AdBoardSetupWizardWindow.DemoScenePath)
            {
                FC26AdBoardSetupWizardWindow.BuildStadiumAdBoardsDemoScene(
                    boards.perimeterLayout, boards.transitionStyle, boards.pixelPitchPreset,
                    boards.generateRearSteelStruts, boards.customSponsorBannerOrVideo);
                boards = UnityEngine.Object.FindObjectOfType<FC26StadiumAdBoardController>();
            }
            else
            {
                boards.TryAutoBindDefaultTextures();
                boards.RebuildPerimeterBoards(forceRebuildMesh: true);
                boards.SyncMaterialProperties();
            }

            string outDir = Path.Combine(Directory.GetCurrentDirectory(), OutputFolder);
            Directory.CreateDirectory(outDir);

            var camGo = new GameObject("__FC26_AdBoardVerifyCam")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            var cam = camGo.AddComponent<Camera>();
            cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 700f;
            cam.allowMSAA = true;
            cam.allowHDR = false;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderShadows = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.High;

            float halfW = boards.pitchWidth * 0.5f;
            float halfL = boards.pitchLength * 0.5f;
            float bx = halfW + boards.boardDimensions.touchlineOffsetFromLine;
            float bz = halfL + boards.boardDimensions.goalLineOffsetFromLine;
            Transform root = boards.transform;
            float slot = boards.TotalSlotCycleSeconds;
            float trans = Mathf.Max(0.30f, boards.transitionDuration);

            Shader.SetGlobalFloat(PropUseCustomTime, 1.0f);

            try
            {
                // 0. Calm Horizontal Flow Showcase (Banner 0 mid-flow)
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 0.40f);
                RenderSingleShot(cam, outDir, "00_StadiumHero_GoalAndLEDRibbon.png",
                    root.TransformPoint(new Vector3(-11.5f, 1.95f, halfL - 17.5f)),
                    root.TransformPoint(new Vector3(5.5f, 0.65f, bz - 1.0f)), 40f);

                // 1. Ultra-Close Macro (0.68m): Discrete R/G/B SMD diodes, sun louvers & rounded top safety pad
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 0.40f);
                RenderSingleShot(cam, outDir, "01_Macro_RGBDiodes_Louver_SafetyPad.png",
                    root.TransformPoint(new Vector3(-bx + 0.72f, 0.64f, 6.20f)),
                    root.TransformPoint(new Vector3(-bx + 0.02f, 0.56f, 6.95f)), 38f);

                // 2. 1st Switch -> Vertical Trivision Prism Blinds Mid-Transition (竖向百叶窗)
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 1.0f - trans * 0.48f);
                RenderSingleShot(cam, outDir, "02_TrivisionBlinds_MidTransition_CleanCorner.png",
                    root.TransformPoint(new Vector3(halfW - 8.5f, 1.65f, halfL - 10.5f)),
                    root.TransformPoint(new Vector3(bx - 1.2f, 0.55f, bz - 1.2f)), 40f);

                // 3. 3rd Switch -> Vertical Drum-Roll Push Scroll Mid-Transition (上下滚筒切换)
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 3.0f - trans * 0.48f);
                RenderSingleShot(cam, outDir, "03_VerticalDrumRoll_MidTransition.png",
                    root.TransformPoint(new Vector3(-7.5f, 1.35f, halfL - 12.0f)),
                    root.TransformPoint(new Vector3(2.5f, 0.52f, bz - 0.5f)), 36f);

                // 4. 4th Switch -> Horizontal Venetian Blinds Mid-Transition (横向百叶窗)
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 4.0f - trans * 0.46f);
                RenderSingleShot(cam, outDir, "04_HorizontalVenetianBlinds_MidTransition.png",
                    root.TransformPoint(new Vector3(-7.5f, 1.35f, halfL - 12.0f)),
                    root.TransformPoint(new Vector3(2.5f, 0.52f, bz - 0.5f)), 36f);

                // 5. TV Broadcast Wide Stadium View
                Shader.SetGlobalFloat(PropCustomTimeSec, slot * 4.45f);
                RenderSingleShot(cam, outDir, "05_TVBroadcast_FullPerimeter_EmeraldBanner.png",
                    root.TransformPoint(new Vector3(-22.5f, 16.2f, -4.0f)),
                    root.TransformPoint(new Vector3(4.0f, 0.2f, 28.5f)), 35f);

                File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), DateTime.Now.ToString("O"));
                Debug.Log("[FC26AdBoardVerifier] Captured 6 LED Ad-Board verification screenshots to: " + outDir);
            }
            finally
            {
                Shader.SetGlobalFloat(PropUseCustomTime, EditorApplication.isPlaying ? 0.0f : 1.0f);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void RenderSingleShot(Camera cam, string outDir, string fileName, Vector3 pos, Vector3 lookAt, float fov)
        {
            const int width = 1920;
            const int height = 1080;

            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = fov;

            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 4,
                sRGB = true
            };
            RenderTexture rt = RenderTexture.GetTemporary(desc);
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
