using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FC26StadiumAdBoardsPro.EditorTools
{
    /// <summary>
    /// Deterministic 30fps Cinema Showcase Video Frame Renderer for FC26 Stadium AdBoards Pro.
    /// Renders 5 multi-scale camera clips:
    /// - Clip 01 (24.5s): Opening Medium Hero Shot showcasing overall 3D board look + ALL 6 transitions!
    /// - Clip 02 (5.5s):  Ultra-Macro 40cm Lateral Slider (discrete R|G|B SMD diodes & louvers)
    /// - Clip 03 (7.0s):  One-Take Macro-to-Wide Pull-Back (39cm RGB diodes -> 14.2m wide touchline)
    /// - Clip 04 (5.0s):  Rear Galvanized Steel A-Frame Struts wrapping around 45° corner to front LED
    /// - Clip 05 (6.0s):  Elevated TV Broadcast Stadium Panorama
    /// </summary>
    [InitializeOnLoad]
    public static class FC26AdBoardVideoRecorder
    {
        public const int TargetFps = 30;
        public const string BaseFramesOutputFolder = "Logs/FC26_AdBoard_VideoFrames";
        public const string VideoTriggerFile = "Temp/fc26_adboard_video_trigger.txt";
        public const string RefreshTriggerFile = "Temp/fc26_adboard_refresh_trigger.txt";

        private static readonly int PropLEDUseCustomTime = Shader.PropertyToID("_FC26_LED_UseCustomTime");
        private static readonly int PropLEDCustomTimeSec = Shader.PropertyToID("_FC26_LED_CustomTimeSeconds");
        private static readonly int PropGrassUseCustomTime = Shader.PropertyToID("_FC26_UseCustomTime");
        private static readonly int PropGrassCustomTimeSec = Shader.PropertyToID("_FC26_CustomTimeSeconds");

        private static double _nextTriggerPoll;

        static FC26AdBoardVideoRecorder()
        {
            EditorApplication.update -= PollVideoTrigger;
            EditorApplication.update += PollVideoTrigger;
        }

        private static void PollVideoTrigger()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextTriggerPoll) return;
            _nextTriggerPoll = now + 0.5;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying)
                return;

            string refreshFull = Path.Combine(Directory.GetCurrentDirectory(), RefreshTriggerFile);
            if (File.Exists(refreshFull))
            {
                try { File.Delete(refreshFull); } catch { }
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                return;
            }

            string triggerFull = Path.Combine(Directory.GetCurrentDirectory(), VideoTriggerFile);
            if (!File.Exists(triggerFull)) return;

            string mode = "480p";
            try
            {
                mode = File.ReadAllText(triggerFull).Trim();
                File.Delete(triggerFull);
            }
            catch { }

            if (mode.IndexOf("1080", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                RenderFullHD1080p();
            }
            else
            {
                RenderPreview480p();
            }
        }

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Record 5-Clip LED Showcase Frames (480p 30fps Preview)", priority = 25)]
        public static void RenderPreview480p()
        {
            RenderAllAdBoardClips(854, 480, 2.0f, "480p");
        }

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Record 5-Clip LED Showcase Frames (1080p 30fps Full HD)", priority = 26)]
        public static void RenderFullHD1080p()
        {
            RenderAllAdBoardClips(1920, 1080, 1.5f, "1080p");
        }

        public static void RenderAllAdBoardClips(int outWidth, int outHeight, float ssaaMultiplier, string profileTag)
        {
            EnsureHighFidelityUrpPipeline();

            var boards = UnityEngine.Object.FindObjectOfType<FC26StadiumAdBoardController>();
            if (boards == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                if (activeScene.isDirty || activeScene.rootCount > 0)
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
                Debug.LogError("[FC26AdBoardVideoRecorder] Could not locate or create FC26StadiumAdBoardController.");
                return;
            }

            FC26LEDTransitionStyle prevStyle = boards.transitionStyle;
            float prevSpeed = boards.horizontalScrollSpeed;
            float prevScrollDur = boards.scrollDuration;
            float prevHoldDur = boards.staticHoldDuration;
            float prevTransDur = boards.transitionDuration;
            int prevRows = boards.atlasRowCount;

            // Showcase timing: 2.65s calm readable horizontal flow + 1.30s clear transition = 3.95s/brand
            // So the 24.5s opening Medium Shot cleanly presents ALL 6 brands & ALL 6 transition styles!
            boards.TryAutoBindDefaultTextures();
            boards.atlasRowCount = 6;
            boards.transitionStyle = FC26LEDTransitionStyle.AutoDirectorCycle;
            boards.horizontalScrollSpeed = 0.038f;
            boards.scrollDuration = 2.65f;
            boards.staticHoldDuration = 0.0f;
            boards.transitionDuration = 1.30f;
            boards.RebuildPerimeterBoards(forceRebuildMesh: false);
            boards.SyncMaterialProperties();

            GameObject tempTrack = null;
            Material tempTrackMat = null;
            if (GameObject.Find("StadiumTrack_OuterSurround") == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null) lit = Shader.Find("Standard");
                tempTrackMat = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
                Color trackCol = new Color(0.46f, 0.29f, 0.25f, 1f);
                if (tempTrackMat.HasProperty("_BaseColor")) tempTrackMat.SetColor("_BaseColor", trackCol);
                if (tempTrackMat.HasProperty("_Smoothness")) tempTrackMat.SetFloat("_Smoothness", 0.15f);
                tempTrackMat.color = trackCol;

                tempTrack = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tempTrack.name = "__FC26_TempTrackSurround";
                tempTrack.hideFlags = HideFlags.HideAndDontSave;
                tempTrack.transform.position = boards.transform.position + new Vector3(0f, -0.09f, 0f);
                tempTrack.transform.rotation = boards.transform.rotation;
                tempTrack.transform.localScale = new Vector3(360f, 0.12f, 400f);
                var col = tempTrack.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                var mr = tempTrack.GetComponent<MeshRenderer>();
                mr.sharedMaterial = tempTrackMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            Material prevSkybox = RenderSettings.skybox;
            bool prevFog = RenderSettings.fog;
            FogMode prevFogMode = RenderSettings.fogMode;
            Color prevFogCol = RenderSettings.fogColor;
            float prevFogDensity = RenderSettings.fogDensity;

            Material tempSkyMat = null;
            Shader procSky = Shader.Find("Skybox/Procedural");
            if (procSky != null)
            {
                tempSkyMat = new Material(procSky) { hideFlags = HideFlags.HideAndDontSave };
                tempSkyMat.SetFloat("_SunSize", 0.035f);
                tempSkyMat.SetFloat("_SunSizeConvergence", 6.0f);
                tempSkyMat.SetFloat("_AtmosphereThickness", 0.88f);
                tempSkyMat.SetColor("_SkyTint", new Color(0.46f, 0.62f, 0.82f, 1f));
                tempSkyMat.SetColor("_GroundColor", new Color(0.48f, 0.36f, 0.32f, 1f));
                tempSkyMat.SetFloat("_Exposure", 1.12f);
                RenderSettings.skybox = tempSkyMat;
                DynamicGI.UpdateEnvironment();
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.83f, 0.90f, 1f);
            RenderSettings.fogDensity = 0.0011f;

            string rootOutDir = Path.Combine(Directory.GetCurrentDirectory(), BaseFramesOutputFolder, profileTag);
            if (Directory.Exists(rootOutDir))
            {
                Directory.Delete(rootOutDir, true);
            }
            Directory.CreateDirectory(rootOutDir);

            var camGo = new GameObject("__FC26_AdBoardCinemaCam")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            var cam = camGo.AddComponent<Camera>();
            cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 700f;
            cam.allowMSAA = true;
            cam.allowHDR = false;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderShadows = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.High;

            int ssWidth = Mathf.Max(outWidth, Mathf.RoundToInt(outWidth * ssaaMultiplier));
            int ssHeight = Mathf.Max(outHeight, Mathf.RoundToInt(outHeight * ssaaMultiplier));

            var hiDesc = new RenderTextureDescriptor(ssWidth, ssHeight, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 4,
                sRGB = true
            };
            var loDesc = new RenderTextureDescriptor(outWidth, outHeight, RenderTextureFormat.ARGB32, 0)
            {
                msaaSamples = 1,
                sRGB = true
            };

            RenderTexture rtHi = RenderTexture.GetTemporary(hiDesc);
            rtHi.filterMode = FilterMode.Bilinear;
            RenderTexture rtOut = RenderTexture.GetTemporary(loDesc);
            rtOut.filterMode = FilterMode.Bilinear;
            Texture2D readTex = new Texture2D(outWidth, outHeight, TextureFormat.RGB24, false, false);

            Shader.SetGlobalFloat(PropLEDUseCustomTime, 1.0f);
            Shader.SetGlobalFloat(PropGrassUseCustomTime, 1.0f);

            try
            {
                // =====================================================================
                // CLIP 01 (24.5s = 735 frames): Opening Medium Shot — Overall Look & All 6 Transitions!
                // Steady/gently-gliding 6.8m medium shot framing 1.6 full banners + 3D grass + corner,
                // walking through Vertical Blinds -> Drum-Roll -> Venetian Blinds -> Comb Shutter ->
                // Energy Wave -> Horizontal Push Scroll!
                // =====================================================================
                RenderClip01_OpeningMediumAllTransitions(cam, rtHi, rtOut, readTex, boards,
                    Path.Combine(rootOutDir, "01_MediumHero_AllTransitions_Showcase"), 735, startTimeSec: 0.35f);

                // =====================================================================
                // CLIP 02 (5.5s = 165 frames): Ultra-Macro 40cm Lateral Slider
                // Discrete R|G|B SMD LED Diode Grain + Louvers + Macro Vertical Blinds!
                // =====================================================================
                RenderClip02_UltraMacroRGBDiodes(cam, rtHi, rtOut, readTex, boards,
                    Path.Combine(rootOutDir, "02_UltraMacro_RGBDiodes_And_Blinds"), 165, startTimeSec: 24.50f);

                // =====================================================================
                // CLIP 03 (7.0s = 210 frames): Signature Pull-Back Zoom (39cm -> 14.2m)
                // Starts on RGB Diodes -> Pulls back over 3D grass -> Wide Venetian Blinds!
                // =====================================================================
                RenderClip03_MacroToWidePullBack(cam, rtHi, rtOut, readTex, boards,
                    Path.Combine(rootOutDir, "03_MacroToWide_PullBack_DiodesToWide"), 210, startTimeSec: 29.80f);

                // =====================================================================
                // CLIP 04 (5.0s = 150 frames): 3D Hardware Proof — Rear Steel A-Frame Struts
                // Wraps around 45° Beveled Corner from Rear Kickstands to Front Glowing LED!
                // =====================================================================
                RenderClip04_RearHardwareToFrontCorner(cam, rtHi, rtOut, readTex, boards,
                    Path.Combine(rootOutDir, "04_CornerWrap_RearSteelStruts_To_FrontLED"), 150, startTimeSec: 36.80f);

                // =====================================================================
                // CLIP 05 (6.0s = 180 frames): Elevated TV Broadcast Stadium Panorama
                // Multi-side Perimeter Slow Flow + Full-Stadium Wave & Push Wipes!
                // =====================================================================
                RenderClip05_BroadcastPanorama(cam, rtHi, rtOut, readTex, boards,
                    Path.Combine(rootOutDir, "05_BroadcastPanorama_MultiSideScrollAndWipes"), 180, startTimeSec: 41.80f);

                File.WriteAllText(Path.Combine(rootOutDir, "render_complete.txt"),
                    $"{profileTag}|{outWidth}x{outHeight}|{TargetFps}fps|{DateTime.Now:O}");
                Debug.Log($"[FC26AdBoardVideoRecorder] Rendered 5 LED Ad-Board showcase clips ({profileTag}, {outWidth}x{outHeight} @ {TargetFps}fps, 48.0s total) to: {rootOutDir}");
            }
            finally
            {
                Shader.SetGlobalFloat(PropLEDUseCustomTime, 0.0f);
                Shader.SetGlobalFloat(PropGrassUseCustomTime, 0.0f);

                boards.atlasRowCount = prevRows;
                boards.transitionStyle = prevStyle;
                boards.horizontalScrollSpeed = prevSpeed;
                boards.scrollDuration = prevScrollDur;
                boards.staticHoldDuration = prevHoldDur;
                boards.transitionDuration = prevTransDur;
                boards.SyncMaterialProperties();

                RenderSettings.skybox = prevSkybox;
                RenderSettings.fog = prevFog;
                RenderSettings.fogMode = prevFogMode;
                RenderSettings.fogColor = prevFogCol;
                RenderSettings.fogDensity = prevFogDensity;

                if (tempTrack != null) UnityEngine.Object.DestroyImmediate(tempTrack);
                if (tempTrackMat != null) UnityEngine.Object.DestroyImmediate(tempTrackMat);
                if (tempSkyMat != null) UnityEngine.Object.DestroyImmediate(tempSkyMat);

                UnityEngine.Object.DestroyImmediate(readTex);
                RenderTexture.ReleaseTemporary(rtHi);
                RenderTexture.ReleaseTemporary(rtOut);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void SetDeterministicTime(float tSec)
        {
            Shader.SetGlobalFloat(PropLEDCustomTimeSec, tSec);
            Shader.SetGlobalFloat(PropGrassCustomTimeSec, tSec);
        }

        private static void RenderClip01_OpeningMediumAllTransitions(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26StadiumAdBoardController ctrl, string clipDir, int totalFrames, float startTimeSec)
        {
            Directory.CreateDirectory(clipDir);
            Transform root = ctrl.transform;
            float halfW = ctrl.pitchWidth * 0.5f;
            float halfL = ctrl.pitchLength * 0.5f;
            float bx = halfW + ctrl.boardDimensions.touchlineOffsetFromLine;
            float bz = halfL + ctrl.boardDimensions.goalLineOffsetFromLine;
            float H = ctrl.boardDimensions.boardHeight;

            // Calm, unhurried Medium Shot (~6.4m..7.6m away, y = 1.08m..1.28m) gliding slowly along the
            // East touchline & penalty area toward the NE 45° beveled corner & North goal-back ribbon!
            // Keeps ~1.6 complete sponsor banners large & centered so all 6 transitions shine clearly!
            Vector3 p0 = root.TransformPoint(new Vector3(bx - 6.30f, 1.06f, 16.5f));
            Vector3 p1 = root.TransformPoint(new Vector3(bx - 6.80f, 1.14f, 24.5f));
            Vector3 p2 = root.TransformPoint(new Vector3(bx - 7.40f, 1.22f, 32.5f));
            Vector3 p3 = root.TransformPoint(new Vector3(bx - 8.20f, 1.30f, 39.5f));

            Vector3 l0 = root.TransformPoint(new Vector3(bx - 0.10f, H * 0.52f, 23.8f));
            Vector3 l1 = root.TransformPoint(new Vector3(bx - 0.15f, H * 0.53f, 32.8f));
            Vector3 l2 = root.TransformPoint(new Vector3(bx - 0.55f, H * 0.54f, 43.2f));
            Vector3 l3 = root.TransformPoint(new Vector3(bx - 2.40f, H * 0.56f, bz - 1.2f));

            for (int f = 0; f < totalFrames; f++)
            {
                float elapsed = f / (float)TargetFps;
                SetDeterministicTime(startTimeSec + elapsed);

                float u = f / (float)(totalFrames - 1);
                float s = Mathf.Lerp(u, SmoothStep3(u), 0.35f);

                cam.transform.position = EvalCubicBezier(p0, p1, p2, p3, s);
                cam.transform.LookAt(EvalCubicBezier(l0, l1, l2, l3, s));
                cam.fieldOfView = 35.5f;

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip02_UltraMacroRGBDiodes(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26StadiumAdBoardController ctrl, string clipDir, int totalFrames, float startTimeSec)
        {
            Directory.CreateDirectory(clipDir);
            Transform root = ctrl.transform;
            float bx = ctrl.pitchWidth * 0.5f + ctrl.boardDimensions.touchlineOffsetFromLine;
            float H = ctrl.boardDimensions.boardHeight;

            for (int f = 0; f < totalFrames; f++)
            {
                float elapsed = f / (float)TargetFps;
                SetDeterministicTime(startTimeSec + elapsed);

                float u = f / (float)(totalFrames - 1);
                float s = Mathf.Lerp(u, SmoothStep3(u), 0.45f);

                float zPos = Mathf.Lerp(5.20f, 6.30f, s);
                float distFromBoard = Mathf.Lerp(0.41f, 0.52f, SmoothStep3(u));
                float yPos = Mathf.Lerp(H * 0.50f, H * 0.62f, SmoothStep3(u));

                Vector3 pos = root.TransformPoint(new Vector3(-bx + distFromBoard, yPos, zPos));
                Vector3 look = root.TransformPoint(new Vector3(-bx - 0.03f, yPos - 0.02f, zPos + 0.16f));

                cam.transform.position = pos;
                cam.transform.LookAt(look);
                cam.fieldOfView = Mathf.Lerp(25.5f, 28.0f, s);

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip03_MacroToWidePullBack(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26StadiumAdBoardController ctrl, string clipDir, int totalFrames, float startTimeSec)
        {
            Directory.CreateDirectory(clipDir);
            Transform root = ctrl.transform;
            float bx = ctrl.pitchWidth * 0.5f + ctrl.boardDimensions.touchlineOffsetFromLine;
            float H = ctrl.boardDimensions.boardHeight;

            Vector3 p0 = root.TransformPoint(new Vector3(-bx + 0.39f, H * 0.52f, 11.20f));
            Vector3 p1 = root.TransformPoint(new Vector3(-bx + 1.45f, 0.68f, 9.80f));
            Vector3 p2 = root.TransformPoint(new Vector3(-bx + 6.80f, 1.35f, 5.20f));
            Vector3 p3 = root.TransformPoint(new Vector3(-bx + 14.20f, 2.15f, 1.50f));

            Vector3 l0 = root.TransformPoint(new Vector3(-bx - 0.03f, H * 0.50f, 11.34f));
            Vector3 l1 = root.TransformPoint(new Vector3(-bx - 0.05f, H * 0.52f, 12.60f));
            Vector3 l2 = root.TransformPoint(new Vector3(-bx - 0.10f, H * 0.54f, 15.20f));
            Vector3 l3 = root.TransformPoint(new Vector3(-bx + 1.20f, H * 0.55f, 19.80f));

            for (int f = 0; f < totalFrames; f++)
            {
                float elapsed = f / (float)TargetFps;
                SetDeterministicTime(startTimeSec + elapsed);

                float pullRaw = Mathf.Clamp01((elapsed - 0.80f) / 4.20f);
                float s = SmoothStep5(pullRaw);

                float endDrift = Mathf.Clamp01((elapsed - 4.80f) / 2.20f);
                Vector3 driftVec = root.TransformVector(new Vector3(0.25f * SmoothStep3(endDrift), 0f, 0.50f * SmoothStep3(endDrift)));

                Vector3 pos = EvalCubicBezier(p0, p1, p2, p3, s) + driftVec;
                Vector3 look = EvalCubicBezier(l0, l1, l2, l3, s);

                cam.transform.position = pos;
                cam.transform.LookAt(look);
                cam.fieldOfView = Mathf.Lerp(26.0f, 39.0f, s);

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip04_RearHardwareToFrontCorner(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26StadiumAdBoardController ctrl, string clipDir, int totalFrames, float startTimeSec)
        {
            Directory.CreateDirectory(clipDir);
            Transform root = ctrl.transform;
            float halfW = ctrl.pitchWidth * 0.5f;
            float halfL = ctrl.pitchLength * 0.5f;
            float bx = halfW + ctrl.boardDimensions.touchlineOffsetFromLine;
            float bz = halfL + ctrl.boardDimensions.goalLineOffsetFromLine;
            float H = ctrl.boardDimensions.boardHeight;

            Vector3 p0 = root.TransformPoint(new Vector3(bx - 7.8f, 1.12f, bz + 2.55f));
            Vector3 p1 = root.TransformPoint(new Vector3(bx + 2.4f, 1.25f, bz + 1.85f));
            Vector3 p2 = root.TransformPoint(new Vector3(bx + 1.2f, 1.35f, bz - 5.20f));
            Vector3 p3 = root.TransformPoint(new Vector3(bx - 5.6f, 1.28f, bz - 9.80f));

            Vector3 l0 = root.TransformPoint(new Vector3(bx - 2.6f, H * 0.46f, bz - 0.15f));
            Vector3 l1 = root.TransformPoint(new Vector3(bx - 1.2f, H * 0.52f, bz - 1.20f));
            Vector3 l2 = root.TransformPoint(new Vector3(bx - 1.8f, H * 0.54f, bz - 1.50f));
            Vector3 l3 = root.TransformPoint(new Vector3(bx - 2.5f, H * 0.54f, bz - 0.60f));

            for (int f = 0; f < totalFrames; f++)
            {
                float elapsed = f / (float)TargetFps;
                SetDeterministicTime(startTimeSec + elapsed);

                float u = f / (float)(totalFrames - 1);
                float s = SmoothStep3(u);

                cam.transform.position = EvalCubicBezier(p0, p1, p2, p3, s);
                cam.transform.LookAt(EvalCubicBezier(l0, l1, l2, l3, s));
                cam.fieldOfView = 39.0f;

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip05_BroadcastPanorama(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26StadiumAdBoardController ctrl, string clipDir, int totalFrames, float startTimeSec)
        {
            Directory.CreateDirectory(clipDir);
            Transform root = ctrl.transform;

            Vector3 pStart = root.TransformPoint(new Vector3(-21.5f, 14.8f, -6.0f));
            Vector3 pEnd   = root.TransformPoint(new Vector3(14.5f, 9.2f, 6.0f));

            Vector3 lStart = root.TransformPoint(new Vector3(4.5f, 0.35f, 34.0f));
            Vector3 lEnd   = root.TransformPoint(new Vector3(-2.5f, 0.45f, 40.5f));

            for (int f = 0; f < totalFrames; f++)
            {
                float elapsed = f / (float)TargetFps;
                SetDeterministicTime(startTimeSec + elapsed);

                float u = f / (float)(totalFrames - 1);
                float s = Mathf.Lerp(u, SmoothStep3(u), 0.45f);

                cam.transform.position = Vector3.Lerp(pStart, pEnd, s);
                cam.transform.LookAt(Vector3.Lerp(lStart, lEnd, s));
                cam.fieldOfView = 35.5f;

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void CaptureSingleFrame(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            string outDir, int frameIndex)
        {
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rtHi;
                cam.Render();
                cam.targetTexture = null;

                Graphics.Blit(rtHi, rtOut);

                RenderTexture.active = rtOut;
                readTex.ReadPixels(new Rect(0, 0, rtOut.width, rtOut.height), 0, 0);
                readTex.Apply(false);

                byte[] jpg = readTex.EncodeToJPG(97);
                string filePath = Path.Combine(outDir, $"frame_{frameIndex:D4}.jpg");
                File.WriteAllBytes(filePath, jpg);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = prevActive;
            }
        }

        private static void EnsureHighFidelityUrpPipeline()
        {
            UniversalRenderPipelineAsset hiUrp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                "Assets/Settings/URP-HighFidelity.asset");
            if (hiUrp != null)
            {
                hiUrp.shadowDistance = Mathf.Max(hiUrp.shadowDistance, 95f);
                hiUrp.shadowCascadeCount = 4;
                QualitySettings.renderPipeline = hiUrp;
                GraphicsSettings.renderPipelineAsset = hiUrp;
            }
        }

        private static float SmoothStep3(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothStep5(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static Vector3 EvalCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            float u2 = u * u;
            float t2 = t * t;
            return (u2 * u) * p0
                 + (3f * u2 * t) * p1
                 + (3f * u * t2) * p2
                 + (t2 * t) * p3;
        }
    }
}
