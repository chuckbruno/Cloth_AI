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
                // 0. Exact EA Sports FC Broadcast Sideline Camera Match (Goal on right, penalty arc center-left!):
                RenderSingleShot(cam, outDir, "00_EA_Broadcast_MatchAngle.png",
                    pitch.transform.TransformPoint(new Vector3(41.5f, 16.5f, 25.5f)),
                    pitch.transform.TransformPoint(new Vector3(-1.5f, 0.2f, 36.5f)), 31f);

                // 1. Macro Close-Up: Taller fuller 3D blades, ball shadow & natural grass nuance
                RenderSingleShot(cam, outDir, "01_Macro_BallAndBlades.png",
                    ballPos + new Vector3(-0.55f, 0.28f, -0.72f),
                    ballPos + new Vector3(0.05f, 0.03f, 0.35f), 42f);

                // 2. Mid-Range Penalty/GoalMouth View: Tactile 3D grass visible across 10m-25m + earthy goalmouth patches!
                Vector3 northGoal = pitch.transform.TransformPoint(new Vector3(0f, 0f, halfL));
                RenderSingleShot(cam, outDir, "02_LowAngle_PenaltyKick.png",
                    northGoal + new Vector3(-2.6f, 1.55f, -14.8f),
                    northGoal + new Vector3(0f, 0.75f, 0.5f), 45f);

                // 3 & 4. Camera-Rotation Pair on EXACT SAME Turf Target (0, 0, 18):
                //        Proves dynamic view-angle grass fiber light/dark color shifting when rotating camera!
                Vector3 inspectPoint = pitch.transform.TransformPoint(new Vector3(2.0f, 0.0f, 16.0f));
                RenderSingleShot(cam, outDir, "03_CameraOrbit_ViewA.png",
                    inspectPoint + new Vector3(-13.0f, 8.2f, -13.0f),
                    inspectPoint, 44f);

                RenderSingleShot(cam, outDir, "04_CameraOrbit_ViewB_Rotated.png",
                    inspectPoint + new Vector3(13.0f, 8.2f, 11.5f),
                    inspectPoint, 44f);

                // 5. Full-Pitch Overhead (Exact match to user's uploaded screenshot angle!):
                //    Proves ZERO tiling repetition + rich dark-green, light-green & earthy-yellow patches!
                RenderSingleShot(cam, outDir, "05_FullPitch_Overhead_AntiTile.png",
                    pitch.transform.TransformPoint(new Vector3(-56.0f, 68.0f, 0.0f)),
                    pitch.transform.TransformPoint(new Vector3(4.0f, 0.0f, 0.0f)), 52f);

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
