using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GoalNetSim.Editor
{
    public static class GoalNetVideoRecorder
    {
        private const string ScenePath = "Assets/Scenes/ClothSim.unity";
        private static string DefaultOutDir => Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "TestOutputs", "Videos"));
        private const int VideoWidth = 1920;
        private const int VideoHeight = 1080;
        private const int VideoFps = 50;
        private const float FixedDt = 0.01f; // Exact match with ProjectSettings/TimeManager.asset (100 Hz)
        private const int NetSettleSteps = 320; // 3.20s gravity pre-settle so net is 100% motionless in natural equilibrium before every shot!

        private enum SpeedMode
        {
            RealTime_1x,      // 2 physics steps (0.02s) per 50fps video frame
            SlowMo_05x,       // 1 physics step (0.01s) per 50fps video frame
            UltraSlowMo_025x  // 0.5 physics step interpolated per 50fps video frame (true 200Hz -> 50fps)
        }

        private class ShotSegment
        {
            public GoalNetStylePreset preset;
            public bool showTrails;
            public SpeedMode speedMode;
            public int simSteps;
            public Vector3 ballStart;
            public Vector3 ballVel;
            public Vector3 ballAngVel;
            public float magnusScale = 1f;
            public Vector3 camPosStart;
            public Vector3 camPosEnd;
            public Vector3 camLookStart;
            public Vector3 camLookEnd;
            public Vector3 camUpVector = Vector3.up;
            public float camFov = 46f;
        }

        [Serializable]
        private class VideoRequest
        {
            public string outputDir = string.Empty;
        }

        [MenuItem("GoalNetSim/Record Showcase Videos Now")]
        public static void RecordFromMenu()
        {
            ExecuteVideoSuite("{}");
        }

        [MenuItem("GoalNetSim/Record V-View Ground Climb Video Only")]
        public static void RecordVRollFromMenu()
        {
            ExecuteSingleVRollClip("{}");
        }

        public static void ExecuteSingleVRollClip(string rawJson)
        {
            var req = new VideoRequest();
            if (!string.IsNullOrWhiteSpace(rawJson))
            {
                try { JsonUtility.FromJsonOverwrite(rawJson, req); } catch { }
            }

            string outDir = string.IsNullOrWhiteSpace(req.outputDir) ? DefaultOutDir : req.outputDir;
            Directory.CreateDirectory(outDir);
            string outMp4 = Path.Combine(outDir, "08_V视角_贴地滚球高爬网效果_FC26Plush.mp4");
            string ffmpegExe = ResolveFfmpegPath();

            SimulationMode prevSimMode = Physics.simulationMode;
            GoalNetSimulation netSim = null;
            SoccerBallTrailController ballTrail = null;
            bool prevShowTraj = true;
            bool prevShowFull = true;
            GoalNetStylePreset prevPreset = GoalNetStylePreset.FC26Plush;
            Vector3 origBallPos = new Vector3(0f, 0.11f, -6.5f);

            try
            {
                Scene activeScene = EditorSceneManager.GetActiveScene();
                if (activeScene.path != ScenePath)
                {
                    activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject netGo = GameObject.Find("SM_GoalNet");
                GameObject ballGo = GameObject.Find("SoccerBall");
                if (netGo == null || ballGo == null)
                {
                    throw new InvalidOperationException("Missing SM_GoalNet or SoccerBall in ClothSim.unity.");
                }

                var frameBuilder = netGo.GetComponent<GoalFrameBuilder>() ?? netGo.AddComponent<GoalFrameBuilder>();
                frameBuilder.EnsureBuilt();

                var netVisual = netGo.GetComponent<GoalNetVisualController>() ?? netGo.AddComponent<GoalNetVisualController>();
                netVisual.useProceduralCutoutNet = true;
                netVisual.ApplyMaterial();

                netSim = netGo.GetComponent<GoalNetSimulation>() ?? netGo.AddComponent<GoalNetSimulation>();
                prevPreset = netSim.activePreset;

                Rigidbody ballRb = ballGo.GetComponent<Rigidbody>();
                ballRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                ballRb.maxAngularVelocity = 155f;
                netSim.ballRigidbody = ballRb;
                netSim.loadOverridesFromDisk = true;

                var ballVisual = ballGo.GetComponent<SoccerBallVisualController>() ?? ballGo.AddComponent<SoccerBallVisualController>();
                ballVisual.useStripedSpinMaterial = true;
                ballVisual.ApplyMaterial();

                ballTrail = ballGo.GetComponent<SoccerBallTrailController>() ?? ballGo.AddComponent<SoccerBallTrailController>();
                prevShowTraj = ballTrail.showTrajectory;
                prevShowFull = ballTrail.showFullMotionPath;
                ballTrail.SetNetSimReference(netSim);
                ballTrail.EnsureMaterialsReady();

                Physics.simulationMode = SimulationMode.Script;
                netSim.EnsureInitialized();
                netSim.SetPreset(GoalNetStylePreset.FC26Plush, true);

                // Exact [V] bookmark view from RuntimeCameraController: (5.10, 1.45, 2.15) -> (0.0, 1.20, 2.05)
                Vector3 vCamPos = new Vector3(5.10f, 1.45f, 2.15f);
                Vector3 vCamLook = new Vector3(0.0f, 1.22f, 2.12f);

                var segments = new List<ShotSegment>
                {
                    // 1. Real-Time 1.0x: 118 km/h pure ground roller climbing FC26Plush back net
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = false,
                        speedMode = SpeedMode.RealTime_1x,
                        simSteps = 220,
                        ballStart = new Vector3(0.15f, 0.112f, -6.2f),
                        ballVel = new Vector3(0.0f, 0.05f, 32.8f),
                        ballAngVel = new Vector3(136f, 0f, 0f),
                        magnusScale = 0f, // Keep ball glued flat on the grass during approach!
                        camPosStart = vCamPos,
                        camPosEnd = vCamPos,
                        camLookStart = vCamLook,
                        camLookEnd = vCamLook,
                        camFov = 50f
                    },
                    // 2. Slow-Mo 0.5x: 138 km/h heavy topspin ground daisy-cutter climbing high up the back net!
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = false,
                        speedMode = SpeedMode.SlowMo_05x,
                        simSteps = 175,
                        ballStart = new Vector3(0.35f, 0.112f, -5.6f),
                        ballVel = new Vector3(0.0f, 0.05f, 38.4f),
                        ballAngVel = new Vector3(146f, -8f, 0f),
                        magnusScale = 0f,
                        camPosStart = vCamPos,
                        camPosEnd = vCamPos,
                        camLookStart = vCamLook,
                        camLookEnd = vCamLook,
                        camFov = 50f
                    },
                    // 3. Ultra Slow-Mo 0.25x: 146 km/h closer-up V-angle watching the ball roll from grass straight up the billowing net wall!
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = false,
                        speedMode = SpeedMode.UltraSlowMo_025x,
                        simSteps = 125,
                        ballStart = new Vector3(0.45f, 0.112f, -4.6f),
                        ballVel = new Vector3(0.0f, 0.05f, 40.6f),
                        ballAngVel = new Vector3(150f, 0f, 0f),
                        magnusScale = 0f,
                        camPosStart = new Vector3(4.65f, 1.42f, 2.20f),
                        camPosEnd = new Vector3(4.65f, 1.42f, 2.20f),
                        camLookStart = new Vector3(0.25f, 1.22f, 2.25f),
                        camLookEnd = new Vector3(0.25f, 1.28f, 2.30f),
                        camFov = 48f
                    },
                    // 4. Real-Time 1.0x: Diagonal ground skimmer with sidespin rolling diagonally UP across the back net!
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = false,
                        speedMode = SpeedMode.RealTime_1x,
                        simSteps = 220,
                        ballStart = new Vector3(-1.10f, 0.112f, -5.8f),
                        ballVel = new Vector3(4.8f, 0.05f, 36.8f),
                        ballAngVel = new Vector3(144f, -36f, 10f),
                        magnusScale = 0f,
                        camPosStart = vCamPos,
                        camPosEnd = vCamPos,
                        camLookStart = vCamLook,
                        camLookEnd = vCamLook,
                        camFov = 50f
                    }
                };

                // Quick pre-measure of peak climb heights for telemetry verification
                var peakHeights = new List<float>();
                foreach (var seg in segments)
                {
                    PlaceBallOnSettledNet(netSim, ballRb, seg.ballStart, seg.ballVel, seg.ballAngVel, seg.magnusScale);
                    float maxY = 0f;
                    for (int s = 0; s < seg.simSteps; s++)
                    {
                        Physics.Simulate(FixedDt);
                        netSim.StepSimulation(FixedDt);
                        if (ballRb.position.z > 1.6f && ballRb.position.y > maxY)
                        {
                            maxY = ballRb.position.y;
                        }
                    }
                    peakHeights.Add(maxY);
                }

                MeshFilter netMeshFilter = netGo.GetComponent<MeshFilter>();
                RecordClipToMp4(ffmpegExe, outMp4, netSim, netMeshFilter, ballRb, ballTrail, segments);

                string telPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestOutputs", "v_roll_telemetry.json"));
                File.WriteAllText(
                    telPath,
                    $"{{\"mp4\":\"{outMp4.Replace("\\", "\\\\")}\",\"peakClimbHeightsM\":[{string.Join(",", peakHeights.ConvertAll(h => h.ToString("F3")))}]}}",
                    Encoding.UTF8);
                Debug.Log($"[GoalNetVideoRecorder] Recorded V-View Ground Climb MP4 -> {outMp4} (Peak Y: {string.Join("m, ", peakHeights.ConvertAll(h => h.ToString("F2")))}m)");
            }
            finally
            {
                if (ballTrail != null)
                {
                    ballTrail.CleanupOfflineTrailObjects();
                    ballTrail.showTrajectory = prevShowTraj;
                    ballTrail.showFullMotionPath = prevShowFull;
                }
                if (netSim != null)
                {
                    netSim.activePreset = prevPreset;
                    netSim.RestoreEditModeCleanState();
                }
                GameObject ballGoRestore = GameObject.Find("SoccerBall");
                if (ballGoRestore != null)
                {
                    var rb = ballGoRestore.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.position = origBallPos;
                        rb.rotation = Quaternion.identity;
                    }
                    ballGoRestore.transform.SetPositionAndRotation(origBallPos, Quaternion.identity);
                }
                Physics.simulationMode = prevSimMode == SimulationMode.Script ? SimulationMode.FixedUpdate : prevSimMode;
                Physics.SyncTransforms();
            }
        }

        public static void ExecuteVideoSuite(string rawJson)
        {
            var req = new VideoRequest();
            if (!string.IsNullOrWhiteSpace(rawJson))
            {
                try { JsonUtility.FromJsonOverwrite(rawJson, req); } catch { }
            }

            string outDir = string.IsNullOrWhiteSpace(req.outputDir) ? DefaultOutDir : req.outputDir;
            Directory.CreateDirectory(outDir);

            // Clean old numbered trajectory filenames if renaming 04/05 -> 06/07
            TryDeleteIfExists(Path.Combine(outDir, "04_球路效果_24m贝克汉姆与左右内旋香蕉球.mp4"));
            TryDeleteIfExists(Path.Combine(outDir, "05_球路效果_25m卡洛斯外脚背与电梯下坠球.mp4"));

            string ffmpegExe = ResolveFfmpegPath();
            Debug.Log($"[GoalNetVideoRecorder] Starting upgraded 1080p 50fps video capture (with 3.2s net pre-settle) -> {outDir}");

            SimulationMode prevSimMode = Physics.simulationMode;
            GoalNetSimulation netSim = null;
            SoccerBallTrailController ballTrail = null;
            bool prevShowTraj = true;
            bool prevShowFull = true;
            GoalNetStylePreset prevPreset = GoalNetStylePreset.MatchTight;
            Vector3 origBallPos = new Vector3(0f, 0.11f, -6.5f);

            var recordedFiles = new List<string>();
            var swTotal = Stopwatch.StartNew();

            try
            {
                Scene activeScene = EditorSceneManager.GetActiveScene();
                if (activeScene.path != ScenePath)
                {
                    activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject netGo = GameObject.Find("SM_GoalNet");
                GameObject ballGo = GameObject.Find("SoccerBall");
                if (netGo == null || ballGo == null)
                {
                    throw new InvalidOperationException("Missing SM_GoalNet or SoccerBall in ClothSim.unity.");
                }

                var frameBuilder = netGo.GetComponent<GoalFrameBuilder>() ?? netGo.AddComponent<GoalFrameBuilder>();
                frameBuilder.EnsureBuilt();

                var netVisual = netGo.GetComponent<GoalNetVisualController>() ?? netGo.AddComponent<GoalNetVisualController>();
                netVisual.useProceduralCutoutNet = true;
                netVisual.ApplyMaterial();

                netSim = netGo.GetComponent<GoalNetSimulation>() ?? netGo.AddComponent<GoalNetSimulation>();
                prevPreset = netSim.activePreset;

                Rigidbody ballRb = ballGo.GetComponent<Rigidbody>();
                ballRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                ballRb.maxAngularVelocity = 110f;
                netSim.ballRigidbody = ballRb;
                netSim.loadOverridesFromDisk = true;

                var ballVisual = ballGo.GetComponent<SoccerBallVisualController>() ?? ballGo.AddComponent<SoccerBallVisualController>();
                ballVisual.useStripedSpinMaterial = true;
                ballVisual.ApplyMaterial();

                ballTrail = ballGo.GetComponent<SoccerBallTrailController>() ?? ballGo.AddComponent<SoccerBallTrailController>();
                prevShowTraj = ballTrail.showTrajectory;
                prevShowFull = ballTrail.showFullMotionPath;
                ballTrail.SetNetSimReference(netSim);
                ballTrail.EnsureMaterialsReady();

                Physics.simulationMode = SimulationMode.Script;
                netSim.EnsureInitialized();

                MeshFilter netMeshFilter = netGo.GetComponent<MeshFilter>();

                // =========================================================================
                // GROUP 1: 3 Goal-Net Presets (Pre-settled equilibrium + Top-Down Overhead View!)
                // =========================================================================
                GoalNetStylePreset[] netPresets =
                {
                    GoalNetStylePreset.MatchTight,
                    GoalNetStylePreset.FC26Plush,
                    GoalNetStylePreset.StreetLoose
                };
                string[] netFileNames =
                {
                    "01_球网效果_MatchTight_英超紧绷网.mp4",
                    "02_球网效果_FC26Plush_柔顺大鼓包.mp4",
                    "03_球网效果_StreetLoose_街头松垂网.mp4"
                };

                for (int pIdx = 0; pIdx < netPresets.Length; pIdx++)
                {
                    GoalNetStylePreset preset = netPresets[pIdx];
                    string mp4Path = Path.Combine(outDir, netFileNames[pIdx]);
                    var segments = BuildNetShowcaseSegments(preset);
                    RecordClipToMp4(ffmpegExe, mp4Path, netSim, netMeshFilter, ballRb, ballTrail, segments);
                    recordedFiles.Add(mp4Path);
                }

                // =========================================================================
                // GROUP 2: Top-Down Overhead Wave & Ground-Skimming Roll-Along-Net Showcase!
                // =========================================================================
                string topAndRollMp4 = Path.Combine(outDir, "04_球网专项_顶视图与贴地沿网滚动效果.mp4");
                var topAndRollSegs = BuildTopViewAndGroundRollSegments();
                RecordClipToMp4(ffmpegExe, topAndRollMp4, netSim, netMeshFilter, ballRb, ballTrail, topAndRollSegs);
                recordedFiles.Add(topAndRollMp4);

                // =========================================================================
                // GROUP 3: Multi-Angle Side-Net Smash & Top Roof-Net Smash Showcase!
                // =========================================================================
                string multiAngleMp4 = Path.Combine(outDir, "05_球网专项_边网小角度与顶网高射效果.mp4");
                var multiAngleSegs = BuildSideAndRoofNetSegments();
                RecordClipToMp4(ffmpegExe, multiAngleMp4, netSim, netMeshFilter, ballRb, ballTrail, multiAngleSegs);
                recordedFiles.Add(multiAngleMp4);

                // =========================================================================
                // GROUP 4: Ball Trajectory & Magnus Banana Free-Kick Videos (Pre-settled net!)
                // =========================================================================
                netSim.SetPreset(GoalNetStylePreset.FC26Plush, true);

                Vector3 beckhamStart = new Vector3(-2.10f, 0.22f, -23.8f);
                Vector3 beckhamTarget = new Vector3(2.86f, 2.02f, 0.25f);
                Vector3 beckhamAng = new Vector3(34f, -84f, 18f);
                Vector3 beckhamVel = SolveExactPhysXCurvedVelocity(netSim, ballRb, beckhamStart, beckhamTarget, 114f / 3.6f, beckhamAng, 1.95f);

                Vector3 leftWingStart = new Vector3(2.10f, 0.22f, -23.8f);
                Vector3 leftWingTarget = new Vector3(-2.86f, 2.02f, 0.25f);
                Vector3 leftWingAng = new Vector3(34f, 84f, -18f);
                Vector3 leftWingVel = SolveExactPhysXCurvedVelocity(netSim, ballRb, leftWingStart, leftWingTarget, 114f / 3.6f, leftWingAng, 1.95f);

                Vector3 carlosStart = new Vector3(0.65f, 0.22f, -25.5f);
                Vector3 carlosTarget = new Vector3(2.98f, 1.32f, 0.25f);
                Vector3 carlosAng = new Vector3(24f, -88f, 22f);
                Vector3 carlosVel = SolveExactPhysXCurvedVelocity(netSim, ballRb, carlosStart, carlosTarget, 126f / 3.6f, carlosAng, 2.10f);

                Vector3 dipStart = new Vector3(0.0f, 0.22f, -23.8f);
                Vector3 dipTarget = new Vector3(0.35f, 1.92f, 0.25f);
                Vector3 dipAng = new Vector3(84f, -10f, 3f);
                Vector3 dipVel = SolveExactPhysXCurvedVelocity(netSim, ballRb, dipStart, dipTarget, 110f / 3.6f, dipAng, 1.95f);

                string trajMp4A = Path.Combine(outDir, "06_球路效果_24m贝克汉姆与左右内旋香蕉球.mp4");
                var trajSegsA = new List<ShotSegment>
                {
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.RealTime_1x,
                        simSteps = 230,
                        ballStart = beckhamStart,
                        ballVel = beckhamVel,
                        ballAngVel = beckhamAng,
                        magnusScale = 1.95f,
                        camPosStart = new Vector3(-2.95f, 2.80f, -29.4f),
                        camPosEnd = new Vector3(-2.35f, 2.65f, -27.2f),
                        camLookStart = new Vector3(0.6f, 1.45f, -4.0f),
                        camLookEnd = new Vector3(1.1f, 1.35f, 1.2f),
                        camFov = 46f
                    },
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.SlowMo_05x,
                        simSteps = 175,
                        ballStart = beckhamStart,
                        ballVel = beckhamVel,
                        ballAngVel = beckhamAng,
                        magnusScale = 1.95f,
                        camPosStart = new Vector3(-8.2f, 6.2f, -20.5f),
                        camPosEnd = new Vector3(-6.4f, 5.2f, -15.5f),
                        camLookStart = new Vector3(1.2f, 1.2f, -6.5f),
                        camLookEnd = new Vector3(1.6f, 1.25f, 1.2f),
                        camFov = 48f
                    },
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.RealTime_1x,
                        simSteps = 230,
                        ballStart = leftWingStart,
                        ballVel = leftWingVel,
                        ballAngVel = leftWingAng,
                        magnusScale = 1.95f,
                        camPosStart = new Vector3(2.95f, 2.80f, -29.4f),
                        camPosEnd = new Vector3(2.35f, 2.65f, -27.2f),
                        camLookStart = new Vector3(-0.6f, 1.45f, -4.0f),
                        camLookEnd = new Vector3(-1.1f, 1.35f, 1.2f),
                        camFov = 46f
                    }
                };
                RecordClipToMp4(ffmpegExe, trajMp4A, netSim, netMeshFilter, ballRb, ballTrail, trajSegsA);
                recordedFiles.Add(trajMp4A);

                string trajMp4B = Path.Combine(outDir, "07_球路效果_25m卡洛斯外脚背与电梯下坠球.mp4");
                var trajSegsB = new List<ShotSegment>
                {
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.RealTime_1x,
                        simSteps = 225,
                        ballStart = carlosStart,
                        ballVel = carlosVel,
                        ballAngVel = carlosAng,
                        magnusScale = 2.10f,
                        camPosStart = new Vector3(0.25f, 2.45f, -30.8f),
                        camPosEnd = new Vector3(0.65f, 2.35f, -28.6f),
                        camLookStart = new Vector3(1.8f, 1.35f, -4.0f),
                        camLookEnd = new Vector3(1.6f, 1.25f, 1.3f),
                        camFov = 45f
                    },
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.SlowMo_05x,
                        simSteps = 165,
                        ballStart = carlosStart,
                        ballVel = carlosVel,
                        ballAngVel = carlosAng,
                        magnusScale = 2.10f,
                        camPosStart = new Vector3(5.6f, 2.45f, 4.8f),
                        camPosEnd = new Vector3(4.9f, 2.15f, 4.2f),
                        camLookStart = new Vector3(2.2f, 1.35f, -10.5f),
                        camLookEnd = new Vector3(2.2f, 1.15f, 0.8f),
                        camFov = 46f
                    },
                    new ShotSegment
                    {
                        preset = GoalNetStylePreset.FC26Plush,
                        showTrails = true,
                        speedMode = SpeedMode.SlowMo_05x,
                        simSteps = 185,
                        ballStart = dipStart,
                        ballVel = dipVel,
                        ballAngVel = dipAng,
                        magnusScale = 1.95f,
                        camPosStart = new Vector3(13.8f, 2.65f, -11.8f),
                        camPosEnd = new Vector3(12.2f, 2.45f, -9.2f),
                        camLookStart = new Vector3(0.0f, 2.15f, -11.5f),
                        camLookEnd = new Vector3(0.2f, 1.45f, -1.5f),
                        camFov = 44f
                    }
                };
                RecordClipToMp4(ffmpegExe, trajMp4B, netSim, netMeshFilter, ballRb, ballTrail, trajSegsB);
                recordedFiles.Add(trajMp4B);

                swTotal.Stop();
                WriteVideoSummaryJson(recordedFiles, (float)swTotal.Elapsed.TotalSeconds);
                Debug.Log($"[GoalNetVideoRecorder] Successfully recorded {recordedFiles.Count} upgraded 1080p MP4 videos in {swTotal.Elapsed.TotalSeconds:F1}s!");
            }
            finally
            {
                if (ballTrail != null)
                {
                    ballTrail.CleanupOfflineTrailObjects();
                    ballTrail.showTrajectory = prevShowTraj;
                    ballTrail.showFullMotionPath = prevShowFull;
                }

                if (netSim != null)
                {
                    netSim.activePreset = prevPreset;
                    netSim.RestoreEditModeCleanState();
                }

                GameObject ballGoRestore = GameObject.Find("SoccerBall");
                if (ballGoRestore != null)
                {
                    var rb = ballGoRestore.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.position = origBallPos;
                        rb.rotation = Quaternion.identity;
                    }
                    ballGoRestore.transform.SetPositionAndRotation(origBallPos, Quaternion.identity);
                }

                Physics.simulationMode = prevSimMode == SimulationMode.Script ? SimulationMode.FixedUpdate : prevSimMode;
                Physics.SyncTransforms();
            }
        }

        private static List<ShotSegment> BuildNetShowcaseSegments(GoalNetStylePreset preset)
        {
            return new List<ShotSegment>
            {
                // 1. Stadium Quarter View (1.0x Real-Time, pre-settled motionless net!)
                new ShotSegment
                {
                    preset = preset,
                    showTrails = false,
                    speedMode = SpeedMode.RealTime_1x,
                    simSteps = 210,
                    ballStart = new Vector3(-0.45f, 0.32f, -7.2f),
                    ballVel = new Vector3(2.85f, 5.25f, 30.45f),
                    ballAngVel = new Vector3(32f, -22f, 6f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(-4.15f, 2.25f, -6.2f),
                    camPosEnd = new Vector3(-3.65f, 2.05f, -5.4f),
                    camLookStart = new Vector3(0.25f, 1.22f, 1.15f),
                    camLookEnd = new Vector3(0.45f, 1.05f, 1.55f),
                    camFov = 45f
                },
                // 2. Side-Rear Bulge Close-Up (0.25x Ultra Slow-Motion)
                new ShotSegment
                {
                    preset = preset,
                    showTrails = false,
                    speedMode = SpeedMode.UltraSlowMo_025x,
                    simSteps = 92,
                    ballStart = new Vector3(0.0f, 0.88f, -5.2f),
                    ballVel = new Vector3(0.55f, 2.35f, 33.75f),
                    ballAngVel = new Vector3(34f, -16f, 6f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(5.15f, 1.45f, 2.05f),
                    camPosEnd = new Vector3(4.85f, 1.38f, 2.25f),
                    camLookStart = new Vector3(0.0f, 1.25f, 1.85f),
                    camLookEnd = new Vector3(0.1f, 1.15f, 2.05f),
                    camFov = 40f
                },
                // 3. NEW: Top-Down Overhead View (0.5x Slow-Motion looking straight down on goal roof & back-net bulge!)
                new ShotSegment
                {
                    preset = preset,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 135,
                    ballStart = new Vector3(0.0f, 0.65f, -5.6f),
                    ballVel = new Vector3(0.35f, 3.15f, 32.80f),
                    ballAngVel = new Vector3(30f, -12f, 0f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(0.0f, 8.35f, 1.35f),
                    camPosEnd = new Vector3(0.0f, 7.85f, 1.45f),
                    camLookStart = new Vector3(0.0f, 0.60f, 1.36f),
                    camLookEnd = new Vector3(0.0f, 0.60f, 1.46f),
                    camUpVector = Vector3.forward, // Align top of screen with +Z (back of goal at top of frame!)
                    camFov = 50f
                },
                // 4. Inside-Goal Pocket Close-Up (0.5x Slow-Motion)
                new ShotSegment
                {
                    preset = preset,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 130,
                    ballStart = new Vector3(-0.85f, 0.35f, -6.8f),
                    ballVel = new Vector3(6.45f, 5.10f, 28.85f),
                    ballAngVel = new Vector3(28f, -34f, 8f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(-1.35f, 1.42f, -1.35f),
                    camPosEnd = new Vector3(-1.05f, 1.28f, -0.85f),
                    camLookStart = new Vector3(1.15f, 1.25f, 1.95f),
                    camLookEnd = new Vector3(1.35f, 0.95f, 1.85f),
                    camFov = 48f
                }
            };
        }

        private static List<ShotSegment> BuildTopViewAndGroundRollSegments()
        {
            return new List<ShotSegment>
            {
                // 1. Overhead Top-Down View (0.5x Slow-Mo): 135 km/h center-right thunderbolt creating wide symmetrical wave across FC26Plush net
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 145,
                    ballStart = new Vector3(-0.20f, 0.65f, -5.5f),
                    ballVel = new Vector3(1.85f, 3.30f, 36.80f),
                    ballAngVel = new Vector3(34f, -20f, 5f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(0.0f, 8.20f, 1.35f),
                    camPosEnd = new Vector3(0.0f, 7.65f, 1.50f),
                    camLookStart = new Vector3(0.0f, 0.60f, 1.36f),
                    camLookEnd = new Vector3(0.0f, 0.60f, 1.51f),
                    camUpVector = Vector3.forward,
                    camFov = 50f
                },
                // 2. Overhead Top-Down View (0.5x Slow-Mo): Ground-Skimming Daisy-Cutter hitting lower left side-net & rolling continuously along back net!
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 195,
                    ballStart = new Vector3(-0.35f, 0.14f, -4.6f),
                    ballVel = new Vector3(-13.8f, 0.35f, 29.5f),
                    ballAngVel = new Vector3(26f, 56f, -12f), // Right-curling sidespin helps ball hug & roll along inside of net corner -> back net!
                    magnusScale = 1f,
                    camPosStart = new Vector3(-0.35f, 8.05f, 1.25f),
                    camPosEnd = new Vector3(-0.15f, 7.55f, 1.40f),
                    camLookStart = new Vector3(-0.35f, 0.30f, 1.26f),
                    camLookEnd = new Vector3(-0.15f, 0.30f, 1.41f),
                    camUpVector = Vector3.forward,
                    camFov = 50f
                },
                // 3. Low Turf-Level Tracking Close-Up (0.5x Slow-Mo): Watching the exact same ground-skimmer hit lower side net & roll along net skirt!
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 195,
                    ballStart = new Vector3(-0.35f, 0.14f, -4.6f),
                    ballVel = new Vector3(-13.8f, 0.35f, 29.5f),
                    ballAngVel = new Vector3(26f, 56f, -12f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(1.65f, 0.92f, -1.45f),
                    camPosEnd = new Vector3(1.15f, 0.78f, -0.55f),
                    camLookStart = new Vector3(-2.65f, 0.32f, 0.85f),
                    camLookEnd = new Vector3(-1.35f, 0.25f, 1.95f),
                    camFov = 46f
                },
                // 4. Opposite Ground-Skimmer into Right Side-Corner Rolling Left Along Back Net (1.0x Real-Time Diagonal View)
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.RealTime_1x,
                    simSteps = 220,
                    ballStart = new Vector3(0.35f, 0.14f, -4.8f),
                    ballVel = new Vector3(13.6f, 0.32f, 30.2f),
                    ballAngVel = new Vector3(26f, -56f, 12f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(-2.65f, 1.55f, -3.2f),
                    camPosEnd = new Vector3(-2.15f, 1.38f, -2.4f),
                    camLookStart = new Vector3(2.25f, 0.42f, 1.15f),
                    camLookEnd = new Vector3(0.85f, 0.32f, 1.95f),
                    camFov = 46f
                }
            };
        }

        private static List<ShotSegment> BuildSideAndRoofNetSegments()
        {
            return new List<ShotSegment>
            {
                // 1. Sharp-Angle Smash into LEFT SIDE NET (0.5x Slow-Mo from Outside-Left Camera watching side panel balloon outward!)
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 145,
                    ballStart = new Vector3(-0.35f, 0.52f, -4.5f),
                    ballVel = new Vector3(-14.6f, 3.35f, 25.2f),
                    ballAngVel = new Vector3(24f, -38f, 8f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(-6.45f, 1.48f, -0.65f),
                    camPosEnd = new Vector3(-6.05f, 1.38f, -0.15f),
                    camLookStart = new Vector3(-3.35f, 1.10f, 1.15f),
                    camLookEnd = new Vector3(-3.15f, 0.95f, 1.35f),
                    camFov = 42f
                },
                // 2. Sharp-Angle Smash into RIGHT SIDE NET (0.5x Slow-Mo from Inside-Goal Diagonal View watching side net wrap & absorb!)
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 145,
                    ballStart = new Vector3(0.35f, 0.52f, -4.5f),
                    ballVel = new Vector3(14.6f, 3.45f, 25.2f),
                    ballAngVel = new Vector3(24f, 38f, -8f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(-2.15f, 1.45f, -1.65f),
                    camPosEnd = new Vector3(-1.75f, 1.35f, -1.10f),
                    camLookStart = new Vector3(3.15f, 1.12f, 1.10f),
                    camLookEnd = new Vector3(2.85f, 0.85f, 1.35f),
                    camFov = 48f
                },
                // 3. Close-Range Rising Rocket into TOP ROOF NET (0.25x Ultra Slow-Mo Low-Angle Upward View watching roof net lift into a dome!)
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.UltraSlowMo_025x,
                    simSteps = 96,
                    ballStart = new Vector3(0.0f, 0.35f, -3.20f),
                    ballVel = new Vector3(0.35f, 14.15f, 22.80f), // Sneaks cleanly under y=2.50m crossbar at z=0 (y≈2.26m) & blasts upward into roof net!
                    ballAngVel = new Vector3(-32f, 12f, 0f),      // Backspin adds extra upward lift into roof net!
                    magnusScale = 1f,
                    camPosStart = new Vector3(-2.35f, 0.85f, -1.55f),
                    camPosEnd = new Vector3(-1.95f, 0.95f, -1.15f),
                    camLookStart = new Vector3(0.10f, 2.25f, 0.95f),
                    camLookEnd = new Vector3(0.15f, 2.15f, 1.35f),
                    camFov = 50f
                },
                // 4. Close-Range Rising Rocket into TOP ROOF NET (0.5x Slow-Mo Elevated Side Profile View watching roof net billow upward above crossbar!)
                new ShotSegment
                {
                    preset = GoalNetStylePreset.FC26Plush,
                    showTrails = false,
                    speedMode = SpeedMode.SlowMo_05x,
                    simSteps = 145,
                    ballStart = new Vector3(0.0f, 0.35f, -3.20f),
                    ballVel = new Vector3(0.35f, 14.15f, 22.80f),
                    ballAngVel = new Vector3(-32f, 12f, 0f),
                    magnusScale = 1f,
                    camPosStart = new Vector3(5.65f, 2.65f, 1.15f),
                    camPosEnd = new Vector3(5.25f, 2.50f, 1.35f),
                    camLookStart = new Vector3(0.0f, 2.15f, 1.05f),
                    camLookEnd = new Vector3(0.0f, 1.65f, 1.35f),
                    camFov = 44f
                }
            };
        }

        private static Vector3 SolveExactPhysXCurvedVelocity(
            GoalNetSimulation netSim,
            Rigidbody ballRb,
            Vector3 startPos,
            Vector3 targetPos,
            float speedMs,
            Vector3 angVel,
            float magnusScale)
        {
            Vector3 toTarget = targetPos - startPos;
            float estT = Mathf.Max(0.2f, toTarget.magnitude / Mathf.Max(10f, speedMs * 0.90f));
            Vector3 launchDir = (toTarget - 0.5f * Physics.gravity * (estT * estT)).normalized;

            // Settle net once before fast ballistic trials
            SettleNetToEquilibrium(netSim, ballRb, 120);

            for (int iter = 0; iter < 7; iter++)
            {
                netSim.NotifyBallTeleported(startPos, magnusScale);
                ballRb.maxAngularVelocity = 110f;
                ballRb.position = startPos;
                ballRb.rotation = Quaternion.identity;
                ballRb.velocity = launchDir * speedMs;
                ballRb.angularVelocity = angVel;
                ballRb.transform.SetPositionAndRotation(startPos, Quaternion.identity);
                Physics.SyncTransforms();

                Vector3 hitPos = startPos;
                float elapsed = 0f;

                for (int step = 0; step < 240; step++)
                {
                    Vector3 prevPos = ballRb.position;
                    Physics.Simulate(FixedDt);
                    netSim.StepSimulation(FixedDt);
                    Vector3 curPos = ballRb.position;
                    elapsed += FixedDt;

                    if (curPos.z >= targetPos.z && curPos.z > prevPos.z)
                    {
                        float frac = Mathf.Clamp01((targetPos.z - prevPos.z) / (curPos.z - prevPos.z));
                        hitPos = Vector3.Lerp(prevPos, curPos, frac);
                        elapsed -= (1f - frac) * FixedDt;
                        break;
                    }
                    hitPos = curPos;
                }

                Vector3 miss = targetPos - hitPos;
                if (miss.sqrMagnitude < 0.0003f)
                {
                    break;
                }

                Vector3 corrected = launchDir * speedMs + (miss / Mathf.Max(0.20f, elapsed)) * 0.88f;
                if (corrected.z < 5f) corrected.z = 5f;
                launchDir = corrected.normalized;
            }

            netSim.ResetNetToRestPose();
            return launchDir * speedMs;
        }

        private static void RecordClipToMp4(
            string ffmpegExe,
            string outMp4Path,
            GoalNetSimulation netSim,
            MeshFilter netMeshFilter,
            Rigidbody ballRb,
            SoccerBallTrailController ballTrail,
            List<ShotSegment> segments)
        {
            var rt = new RenderTexture(VideoWidth, VideoHeight, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
            var readTex = new Texture2D(VideoWidth, VideoHeight, TextureFormat.RGBA32, false);

            var camGo = new GameObject("__VideoCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowMSAA = true;
            cam.targetTexture = rt;

            TryDeleteIfExists(outMp4Path);

            string tempDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestOutputs"));
            Directory.CreateDirectory(tempDir);
            string asciiTempMp4 = Path.Combine(tempDir, $"__tmp_encode_{Guid.NewGuid():N}.mp4");

            string args = $"-y -f rawvideo -vcodec rawvideo -pix_fmt rgba -s {VideoWidth}x{VideoHeight} -r {VideoFps} -i pipe:0 -vf vflip -c:v libx264 -pix_fmt yuv420p -preset fast -crf 18 -movflags +faststart \"{asciiTempMp4}\"";
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegExe,
                Arguments = args,
                WorkingDirectory = tempDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true
            };

            var stderrLog = new StringBuilder();
            RenderTexture prevActive = RenderTexture.active;

            using (Process proc = new Process { StartInfo = psi })
            {
                proc.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data != null && stderrLog.Length < 16000) stderrLog.AppendLine(e.Data);
                };

                if (!proc.Start())
                {
                    throw new InvalidOperationException("Failed to start ffmpeg process.");
                }
                proc.BeginErrorReadLine();

                try
                {
                    Stream stdin = proc.StandardInput.BaseStream;
                    Vector3[] prevMeshVerts = null;
                    Vector3[] curMeshVerts = null;
                    Vector3[] interpMeshVerts = null;

                    foreach (ShotSegment seg in segments)
                    {
                        netSim.SetPreset(seg.preset, true);
                        // Pre-settle net under gravity for 3.20s so it is 100% still & taut before launching the ball!
                        PlaceBallOnSettledNet(netSim, ballRb, seg.ballStart, seg.ballVel, seg.ballAngVel, seg.magnusScale);

                        ballTrail.CleanupOfflineTrailObjects();
                        ballTrail.showTrajectory = seg.showTrails;
                        ballTrail.showFullMotionPath = seg.showTrails;

                        float simClock = 0f;
                        if (seg.showTrails)
                        {
                            ballTrail.BeginOfflineShotTrail(seg.ballStart, simClock);
                        }

                        cam.fieldOfView = seg.camFov;
                        Mesh simMesh = netMeshFilter != null ? netMeshFilter.sharedMesh : null;
                        if (simMesh != null)
                        {
                            int vCount = simMesh.vertexCount;
                            if (prevMeshVerts == null || prevMeshVerts.Length != vCount)
                            {
                                prevMeshVerts = new Vector3[vCount];
                                curMeshVerts = new Vector3[vCount];
                                interpMeshVerts = new Vector3[vCount];
                            }
                        }

                        if (seg.speedMode == SpeedMode.RealTime_1x)
                        {
                            for (int step = 0; step < seg.simSteps; step += 2)
                            {
                                StepPhysicsAndSync(netSim, ballRb);
                                simClock += FixedDt;
                                if (seg.showTrails) ballTrail.StepOfflineTrail(simClock, FixedDt);

                                StepPhysicsAndSync(netSim, ballRb);
                                simClock += FixedDt;
                                if (seg.showTrails) ballTrail.StepOfflineTrail(simClock, FixedDt);

                                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(step + 2) / seg.simSteps));
                                ApplyCameraPose(cam, seg, u);
                                CaptureAndPipeFrame(cam, rt, readTex, stdin);
                            }
                        }
                        else if (seg.speedMode == SpeedMode.SlowMo_05x)
                        {
                            for (int step = 0; step < seg.simSteps; step++)
                            {
                                StepPhysicsAndSync(netSim, ballRb);
                                simClock += FixedDt;
                                if (seg.showTrails) ballTrail.StepOfflineTrail(simClock, FixedDt);

                                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(step + 1) / seg.simSteps));
                                ApplyCameraPose(cam, seg, u);
                                CaptureAndPipeFrame(cam, rt, readTex, stdin);
                            }
                        }
                        else // UltraSlowMo_025x
                        {
                            for (int step = 0; step < seg.simSteps; step++)
                            {
                                Vector3 pBall0 = ballRb.position;
                                Quaternion rBall0 = ballRb.rotation;
                                if (simMesh != null && prevMeshVerts != null)
                                {
                                    Array.Copy(simMesh.vertices, prevMeshVerts, prevMeshVerts.Length);
                                }

                                StepPhysicsAndSync(netSim, ballRb);
                                Vector3 pBall1 = ballRb.position;
                                Quaternion rBall1 = ballRb.rotation;
                                if (simMesh != null && curMeshVerts != null)
                                {
                                    Array.Copy(simMesh.vertices, curMeshVerts, curMeshVerts.Length);
                                }

                                if (simMesh != null && interpMeshVerts != null)
                                {
                                    for (int vi = 0; vi < interpMeshVerts.Length; vi++)
                                    {
                                        interpMeshVerts[vi] = (prevMeshVerts[vi] + curMeshVerts[vi]) * 0.5f;
                                    }
                                    simMesh.vertices = interpMeshVerts;
                                    simMesh.RecalculateNormals();
                                }
                                ballRb.transform.SetPositionAndRotation(Vector3.Lerp(pBall0, pBall1, 0.5f), Quaternion.Slerp(rBall0, rBall1, 0.5f));
                                simClock += FixedDt * 0.5f;
                                if (seg.showTrails) ballTrail.StepOfflineTrail(simClock, FixedDt * 0.5f);

                                float uMid = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((step + 0.5f) / seg.simSteps));
                                ApplyCameraPose(cam, seg, uMid);
                                CaptureAndPipeFrame(cam, rt, readTex, stdin);

                                if (simMesh != null && curMeshVerts != null)
                                {
                                    simMesh.vertices = curMeshVerts;
                                    simMesh.RecalculateNormals();
                                }
                                ballRb.transform.SetPositionAndRotation(pBall1, rBall1);
                                simClock += FixedDt * 0.5f;
                                if (seg.showTrails) ballTrail.StepOfflineTrail(simClock, FixedDt * 0.5f);

                                float uEnd = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((step + 1.0f) / seg.simSteps));
                                ApplyCameraPose(cam, seg, uEnd);
                                CaptureAndPipeFrame(cam, rt, readTex, stdin);
                            }
                        }
                    }

                    stdin.Flush();
                    stdin.Close();
                    proc.WaitForExit(30000);
                    if (proc.ExitCode != 0)
                    {
                        throw new InvalidOperationException($"ffmpeg exited with code {proc.ExitCode}: {stderrLog}");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(outMp4Path) ?? DefaultOutDir);
                    File.Copy(asciiTempMp4, outMp4Path, true);
                    TryDeleteIfExists(asciiTempMp4);
                }
                catch (Exception ex)
                {
                    try { proc.WaitForExit(1500); } catch { }
                    string errPath = Path.Combine(tempDir, "video_error.txt");
                    try { File.WriteAllText(errPath, ex + "\n\nFFMPEG STDERR:\n" + stderrLog, Encoding.UTF8); } catch { }
                    TryDeleteIfExists(asciiTempMp4);
                    throw new InvalidOperationException($"{ex.Message} | ffmpeg stderr: {stderrLog}", ex);
                }
                finally
                {
                    RenderTexture.active = prevActive;
                    Object.DestroyImmediate(camGo);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(readTex);
                }
            }
        }

        private static void StepPhysicsAndSync(GoalNetSimulation netSim, Rigidbody ballRb)
        {
            Physics.Simulate(FixedDt);
            netSim.StepSimulation(FixedDt);
            ballRb.transform.SetPositionAndRotation(ballRb.position, ballRb.rotation);
            Physics.SyncTransforms();
        }

        private static void ApplyCameraPose(Camera cam, ShotSegment seg, float u)
        {
            Vector3 pos = Vector3.Lerp(seg.camPosStart, seg.camPosEnd, u);
            Vector3 look = Vector3.Lerp(seg.camLookStart, seg.camLookEnd, u);
            Vector3 up = seg.camUpVector.sqrMagnitude > 1e-4f ? seg.camUpVector.normalized : Vector3.up;
            cam.transform.position = pos;
            cam.transform.LookAt(look, up);
        }

        private static void CaptureAndPipeFrame(Camera cam, RenderTexture rt, Texture2D readTex, Stream stdin)
        {
            cam.Render();
            RenderTexture.active = rt;
            readTex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            byte[] raw = readTex.GetRawTextureData();
            stdin.Write(raw, 0, raw.Length);
        }

        private static void SettleNetToEquilibrium(GoalNetSimulation netSim, Rigidbody ballRb, int settleSteps)
        {
            Vector3 farBallPos = new Vector3(0f, 5.0f, -45.0f);
            netSim.ResetNetToRestPose();
            netSim.NotifyBallTeleported(farBallPos, 1f);
            ballRb.velocity = Vector3.zero;
            ballRb.angularVelocity = Vector3.zero;
            ballRb.position = farBallPos;
            ballRb.rotation = Quaternion.identity;
            ballRb.transform.SetPositionAndRotation(farBallPos, Quaternion.identity);
            Physics.SyncTransforms();

            for (int i = 0; i < settleSteps; i++)
            {
                netSim.StepSimulation(FixedDt);
            }
        }

        private static void PlaceBallOnSettledNet(
            GoalNetSimulation netSim,
            Rigidbody ballRb,
            Vector3 pos,
            Vector3 vel,
            Vector3 angVel,
            float magnusScale)
        {
            SettleNetToEquilibrium(netSim, ballRb, NetSettleSteps);
            netSim.NotifyBallTeleported(pos, magnusScale);
            ballRb.maxAngularVelocity = 155f;
            ballRb.position = pos;
            ballRb.rotation = Quaternion.identity;
            ballRb.velocity = vel;
            ballRb.angularVelocity = angVel;
            ballRb.transform.SetPositionAndRotation(pos, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private static void TryDeleteIfExists(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                try { File.Delete(path); } catch { }
            }
        }

        private static string ResolveFfmpegPath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string wingetPkgs = Path.Combine(localAppData, @"Microsoft\WinGet\Packages");
            if (Directory.Exists(wingetPkgs))
            {
                string[] found = Directory.GetFiles(wingetPkgs, "ffmpeg.exe", SearchOption.AllDirectories);
                if (found.Length > 0) return found[0];
            }

            string wingetLink = Path.Combine(localAppData, @"Microsoft\WinGet\Links\ffmpeg.exe");
            if (File.Exists(wingetLink)) return wingetLink;

            return "ffmpeg";
        }

        private static void WriteVideoSummaryJson(List<string> files, float elapsedSec)
        {
            string outJson = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestOutputs", "video_result.json"));
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"utc\": \"{DateTime.UtcNow:O}\",");
            sb.AppendLine($"  \"elapsedSeconds\": {elapsedSec:F2},");
            sb.AppendLine("  \"videos\": [");
            for (int i = 0; i < files.Count; i++)
            {
                string comma = i + 1 < files.Count ? "," : "";
                string escaped = files[i].Replace("\\", "\\\\");
                long bytes = File.Exists(files[i]) ? new FileInfo(files[i]).Length : 0;
                sb.AppendLine($"    {{ \"path\": \"{escaped}\", \"bytes\": {bytes} }}{comma}");
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            File.WriteAllText(outJson, sb.ToString(), Encoding.UTF8);
        }
    }
}
