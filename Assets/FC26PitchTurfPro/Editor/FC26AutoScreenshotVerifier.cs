using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FC26PitchTurfPro.EditorTools
{
    /// <summary>
    /// Renders multi-angle 1920x1080 URP MSAA screenshots of the FC26 Stadium Pitch
    /// (Macro Blades & Ball Shadow, Low Penalty Kick, 10m Mid-Height Ring Check,
    /// 22m High Broadcast Ring Check, and 48m Stadium Overview) for visual QA.
    /// </summary>
    [InitializeOnLoad]
    public static class FC26AutoScreenshotVerifier
    {
        public const string OutputFolder = "Logs/FC26_Screenshots";
        public const string TriggerFile = "Temp/fc26_capture_trigger.txt";

        static FC26AutoScreenshotVerifier()
        {
            EditorApplication.delayCall += CheckPendingCaptureTrigger;
        }

        private static void CheckPendingCaptureTrigger()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += CheckPendingCaptureTrigger;
                return;
            }

            string triggerPath = Path.Combine(Directory.GetCurrentDirectory(), TriggerFile);
            if (File.Exists(triggerPath))
            {
                try { File.Delete(triggerPath); } catch { }
                CaptureAllVerificationAngles();
            }
        }

        [MenuItem("Tools/FC26 Pitch Turf Pro/Capture 5-Angle Verification Screenshots", priority = 20)]
        public static void CaptureMenu()
        {
            CaptureAllVerificationAngles();
        }

        /// <summary>
        /// Entry point for CLI batchmode verification (-executeMethod FC26PitchTurfPro.EditorTools.FC26AutoScreenshotVerifier.RenderBatchScreenshots)
        /// </summary>
        public static void RenderBatchScreenshots()
        {
            FC26PitchSetupWizardWindow.BuildFC26StadiumDemoScene();
            CaptureAllVerificationAngles();
        }

        public static void CaptureAllVerificationAngles()
        {
            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();

            var pitch = UnityEngine.Object.FindObjectOfType<FC26PitchController>();
            bool createdTempScene = false;
            Scene prevScene = SceneManager.GetActiveScene();
            string prevScenePath = prevScene.path;

            if (pitch == null)
            {
                string demoFull = Path.Combine(Directory.GetCurrentDirectory(), FC26PitchSetupWizardWindow.DemoScenePath);
                if (File.Exists(demoFull) && !prevScene.isDirty)
                {
                    EditorSceneManager.OpenScene(FC26PitchSetupWizardWindow.DemoScenePath, OpenSceneMode.Single);
                    pitch = UnityEngine.Object.FindObjectOfType<FC26PitchController>();
                }
                else
                {
                    FC26PitchSetupWizardWindow.BuildFC26StadiumDemoScene();
                    pitch = UnityEngine.Object.FindObjectOfType<FC26PitchController>();
                    createdTempScene = true;
                }
            }

            if (pitch == null)
            {
                Debug.LogError("[FC26ScreenshotVerifier] Could not find or create FC26PitchController.");
                return;
            }

            pitch.TryAutoBindDefaultTurfTextures();
            pitch.ApplyColorThemeIfPreset();
            pitch.RebuildPitchGround(forceRebuildMesh: false);
            pitch.RebuildProceduralTuftMesh();
            pitch.SyncAllMaterialProperties();

            // Locate ball if present for macro shot
            float halfL = pitch.pitchLength * 0.5f;
            float halfW = pitch.pitchWidth * 0.5f;
            Vector3 ballPos = pitch.transform.TransformPoint(new Vector3(0f, 0.11f, halfL - 11.0f));
            var showcase = UnityEngine.Object.FindObjectOfType<FC26StadiumCameraShowcase>();
            if (showcase != null && showcase.soccerBallTransform != null)
            {
                ballPos = showcase.soccerBallTransform.position;
            }

            string outDir = Path.Combine(Directory.GetCurrentDirectory(), OutputFolder);
            Directory.CreateDirectory(outDir);

            var camGo = new GameObject("__FC26_VerificationCamera")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            var cam = camGo.AddComponent<Camera>();
            cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 700f;
            cam.allowMSAA = true;
            cam.allowHDR = true;

            var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderShadows = true;
            urpCamData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCamData.antialiasingQuality = AntialiasingQuality.High;

            try
            {
                // 0. Exact ~42 deg Oblique Downward Ring0->Ring1 & Self-Shadow Test (matches user's screenshot angle!)
                //    First WITH Cast Grass Blade Shadows = TRUE to verify soft translucent shadows & zero dark circle!
                bool prevCast = pitch.castGrassBladeShadows;
                pitch.castGrassBladeShadows = true;
                pitch.SyncAllMaterialProperties();
                RenderSingleShot(cam, outDir, "00_Oblique_ShadowsON_RingTransition.png",
                    pitch.transform.TransformPoint(new Vector3(0.0f, 3.6f, 10.0f)),
                    pitch.transform.TransformPoint(new Vector3(3.2f, 0.0f, 15.8f)), 45f);

                //    Second WITH Cast Grass Blade Shadows = FALSE (default high-FPS mode) at the exact same Ring0->Ring1 angle!
                pitch.castGrassBladeShadows = false;
                pitch.SyncAllMaterialProperties();
                RenderSingleShot(cam, outDir, "01_Oblique_ShadowsOFF_RingTransition.png",
                    pitch.transform.TransformPoint(new Vector3(0.0f, 3.6f, 10.0f)),
                    pitch.transform.TransformPoint(new Vector3(3.2f, 0.0f, 15.8f)), 45f);
                pitch.castGrassBladeShadows = prevCast;
                pitch.SyncAllMaterialProperties();

                // 2. Macro Close-Up: Upright perky 3D blades, soft translucent ball shadow & crisp detail
                RenderSingleShot(cam, outDir, "02_Macro_UprightBlades_BallShadow.png",
                    ballPos + new Vector3(-0.52f, 0.28f, -0.68f),
                    ballPos + new Vector3(0.05f, 0.03f, 0.35f), 42f);

                // 3. Low Penalty / GoalMouth View: Crisp continuous blades from 2m through 22m!
                Vector3 northGoal = pitch.transform.TransformPoint(new Vector3(0f, 0f, halfL));
                RenderSingleShot(cam, outDir, "03_LowAngle_PenaltyKick.png",
                    northGoal + new Vector3(-2.6f, 1.55f, -14.8f),
                    northGoal + new Vector3(0f, 0.75f, 0.5f), 45f);

                // 4. Exact Game View Midfield Broadcast Angle (matches user's red-circled Game View screenshot!):
                //    Sideline camera looking across halfway line + center circle + opposite touchline at 12m-30m!
                RenderSingleShot(cam, outDir, "04_GameView_MidfieldArcCheck.png",
                    pitch.transform.TransformPoint(new Vector3(26.0f, 11.8f, -12.0f)),
                    pitch.transform.TransformPoint(new Vector3(-12.0f, 0.0f, -4.0f)), 45f);

                File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), DateTime.Now.ToString("O"));
                Debug.Log("[FC26ScreenshotVerifier] Captured 5 verification screenshots to: " + outDir);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                if (createdTempScene && !string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
                {
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
                }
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

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(outDir, fileName), png);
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
