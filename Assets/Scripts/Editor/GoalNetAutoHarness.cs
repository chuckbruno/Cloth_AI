using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GoalNetSim.Editor
{
    [InitializeOnLoad]
    public static class GoalNetAutoHarness
    {
        private const string ScenePath = "Assets/Scenes/ClothSim.unity";
        private static string OutputDir => Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "TestOutputs"));
        private static string HeartbeatPath => Path.Combine(OutputDir, "harness_heartbeat.json");
        private static string RefreshRequestPath => Path.Combine(OutputDir, "refresh_request.txt");
        private static string RunRequestPath => Path.Combine(OutputDir, "run_request.json");
        private static string RunCompletePath => Path.Combine(OutputDir, "run_complete.json");
        private static string TelemetryPath => Path.Combine(OutputDir, "telemetry.json");

        private static bool _isRunning;
        private static double _lastPollTime;

        [Serializable]
        private class RunRequest
        {
            public string preset = "Both";
            public bool saveScene = true;
        }

        [Serializable]
        private class ShotSpec
        {
            public string name;
            public Vector3 startPos;
            public Vector3 startVel;
            public Vector3 startAngVel;
        }

        [Serializable]
        private class ShotTelemetry
        {
            public string preset;
            public string shotName;
            public float launchSpeedKmh;
            public float impactSpeedMs;
            public float reboundSpeedMs;
            public float reboundSpeedRatio;
            public float maxPocketDepthM;
            public float maxRestDispM;
            public float maxEdgeStrain;
            public float avgStepTimeMs;
            public float maxStepTimeMs;
            public bool hitNet;
            public bool hitGoalFrame;
            public bool tunnelingDetected;
            public bool hasNaN;
            public bool burstNativeActive;
            public bool settledInsideGoal;
            public Vector3 finalBallPos;
            public int firstContactStep;
            public int peakPocketStep;
            public string stripImagePath;
        }

        [Serializable]
        private class TelemetryReport
        {
            public string timestampUtc;
            public string unityVersion;
            public int simVertexCount;
            public int constraintCount;
            public List<ShotTelemetry> shots = new List<ShotTelemetry>();
        }

        static GoalNetAutoHarness()
        {
            Application.runInBackground = true;
            EditorPrefs.SetBool("kAutoRefresh", true);
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompiled;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
            EditorApplication.delayCall += EnsureSceneUpgradesWiredInEditMode;
            WriteHeartbeat("loaded");
        }

        private static void EnsureSceneUpgradesWiredInEditMode()
        {
            if (_isRunning || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            try
            {
                if (Physics.simulationMode == SimulationMode.Script)
                {
                    Physics.simulationMode = SimulationMode.FixedUpdate;
                    AssetDatabase.SaveAssets();
                }

                Scene activeScene = EditorSceneManager.GetActiveScene();
                if (!activeScene.isLoaded || activeScene.path != ScenePath) return;

                bool modified = false;
                GameObject ballGo = GameObject.Find("SoccerBall");
                GameObject netGo = GameObject.Find("SM_GoalNet");

                SoccerBallVisualController ballVis = null;
                SoccerBallTrailController ballTrail = null;
                if (ballGo != null)
                {
                    ballVis = ballGo.GetComponent<SoccerBallVisualController>();
                    if (ballVis == null)
                    {
                        ballVis = ballGo.AddComponent<SoccerBallVisualController>();
                        ballVis.useStripedSpinMaterial = true;
                        modified = true;
                    }
                    ballVis.ApplyMaterial();

                    ballTrail = ballGo.GetComponent<SoccerBallTrailController>();
                    if (ballTrail == null)
                    {
                        ballTrail = ballGo.AddComponent<SoccerBallTrailController>();
                        ballTrail.showTrajectory = true;
                        modified = true;
                    }
                    ballTrail.EnsureMaterialsReady();

                    var rb = ballGo.GetComponent<Rigidbody>();
                    if (rb != null && rb.maxAngularVelocity < 80f)
                    {
                        rb.maxAngularVelocity = 90f;
                        modified = true;
                    }

                    // If ball was left inside the goal from an earlier test, place it neatly on the kick spot
                    if (ballGo.transform.position.z > 0.5f)
                    {
                        ballGo.transform.SetPositionAndRotation(new Vector3(0f, 0.11f, -6.5f), Quaternion.identity);
                        modified = true;
                    }
                }

                if (Camera.main != null && Camera.main.GetComponent<RuntimeCameraController>() == null)
                {
                    var camCtrl = Camera.main.gameObject.AddComponent<RuntimeCameraController>();
                    if (Camera.main.nearClipPlane > 0.04f) Camera.main.nearClipPlane = 0.04f;
                    camCtrl.SyncAnglesFromTransform();
                    modified = true;
                }

                var shotCtrl = Object.FindObjectOfType<SoccerShotController>();
                if (shotCtrl != null)
                {
                    if (ballVis != null && shotCtrl.ballVisual != ballVis)
                    {
                        shotCtrl.ballVisual = ballVis;
                        modified = true;
                    }
                    if (ballTrail != null && shotCtrl.ballTrail != ballTrail)
                    {
                        shotCtrl.ballTrail = ballTrail;
                        modified = true;
                    }
                }

                if (modified)
                {
                    if (netGo != null)
                    {
                        var netSim = netGo.GetComponent<GoalNetSimulation>();
                        if (netSim != null) netSim.RestoreEditModeCleanState();
                    }
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    EditorSceneManager.SaveScene(activeScene);
                    Debug.Log("[GoalNetAutoHarness] Auto-wired Striped Spin Ball + RuntimeCameraController onto ClothSim.unity.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GoalNetAutoHarness] EnsureSceneUpgradesWiredInEditMode skipped: " + ex.Message);
            }
        }

        private static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages)
        {
            int errs = 0;
            foreach (var m in messages)
            {
                if (m.type == CompilerMessageType.Error) errs++;
            }
            WriteHeartbeat(errs == 0 ? "compiled_ok" : $"compile_errors_{errs}");
        }

        private static void WriteHeartbeat(string state)
        {
            try
            {
                Directory.CreateDirectory(OutputDir);
                string json = $"{{\"state\":\"{state}\",\"utc\":\"{DateTime.UtcNow:O}\",\"isCompiling\":{EditorApplication.isCompiling.ToString().ToLowerInvariant()}}}";
                File.WriteAllText(HeartbeatPath, json);
            }
            catch { }
        }

        private static void OnEditorUpdate()
        {
            if (_isRunning || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now - _lastPollTime < 0.25) return;
            _lastPollTime = now;

            if (File.Exists(RefreshRequestPath))
            {
                try { File.Delete(RefreshRequestPath); } catch { }
                _lastPollTime = now + 2.5;
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                return;
            }

            string vRollReqPath = Path.Combine(OutputDir, "v_roll_request.json");
            if (File.Exists(vRollReqPath))
            {
                string rawVRoll = string.Empty;
                try
                {
                    rawVRoll = File.ReadAllText(vRollReqPath);
                    File.Delete(vRollReqPath);
                }
                catch { }

                _isRunning = true;
                WriteHeartbeat("recording_v_roll");
                try
                {
                    GoalNetVideoRecorder.ExecuteSingleVRollClip(rawVRoll);
                    WriteHeartbeat("v_roll_completed");
                }
                catch (Exception ex)
                {
                    WriteHeartbeat("video_error");
                    Debug.LogError("[GoalNetAutoHarness] V-roll recording failed: " + ex);
                }
                finally
                {
                    _isRunning = false;
                }
                return;
            }

            string videoReqPath = Path.Combine(OutputDir, "video_request.json");
            if (File.Exists(videoReqPath))
            {
                string rawVideoReq = string.Empty;
                try
                {
                    rawVideoReq = File.ReadAllText(videoReqPath);
                    File.Delete(videoReqPath);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GoalNetAutoHarness] Failed reading video_request.json: " + ex.Message);
                    return;
                }

                _isRunning = true;
                WriteHeartbeat("recording_videos");
                try
                {
                    GoalNetVideoRecorder.ExecuteVideoSuite(rawVideoReq);
                    WriteHeartbeat("videos_completed");
                }
                catch (Exception ex)
                {
                    WriteHeartbeat("video_error");
                    Debug.LogError("[GoalNetAutoHarness] Video recording failed: " + ex);
                }
                finally
                {
                    _isRunning = false;
                }
                return;
            }

            if (File.Exists(RunRequestPath))
            {
                RunRequest req = new RunRequest();
                try
                {
                    string raw = File.ReadAllText(RunRequestPath);
                    File.Delete(RunRequestPath);
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        JsonUtility.FromJsonOverwrite(raw, req);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GoalNetAutoHarness] Failed reading run_request.json: " + ex.Message);
                    return;
                }

                ExecuteBenchmarkSuite(req);
            }
        }

        [MenuItem("GoalNetSim/Run Benchmark Suite Now")]
        public static void RunFromMenu()
        {
            ExecuteBenchmarkSuite(new RunRequest { preset = "Both", saveScene = true });
        }

        public static void RunBatchCli()
        {
            var req = new RunRequest { preset = "Both", saveScene = true };
            if (File.Exists(RunRequestPath))
            {
                try
                {
                    string raw = File.ReadAllText(RunRequestPath);
                    File.Delete(RunRequestPath);
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        JsonUtility.FromJsonOverwrite(raw, req);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[GoalNetAutoHarness] Ignoring malformed run_request.json: " + ex.Message);
                }
            }

            bool ok = ExecuteBenchmarkSuite(req);
            if (!ok)
            {
                EditorApplication.Exit(1);
            }
        }

        private static bool ExecuteBenchmarkSuite(RunRequest req)
        {
            _isRunning = true;
            WriteHeartbeat("running");
            Directory.CreateDirectory(OutputDir);

            SimulationMode prevSimMode = Physics.simulationMode;
            GoalNetSimulation netSim = null;
            try
            {
                if (Physics.simulationMode == SimulationMode.Script)
                {
                    Physics.simulationMode = SimulationMode.FixedUpdate;
                    AssetDatabase.SaveAssets();
                }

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

                var netSimLocal = netGo.GetComponent<GoalNetSimulation>() ?? netGo.AddComponent<GoalNetSimulation>();
                netSim = netSimLocal;
                var ballRb = ballGo.GetComponent<Rigidbody>();
                ballRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                ballRb.maxAngularVelocity = 90f;
                netSim.ballRigidbody = ballRb;
                netSim.loadOverridesFromDisk = true;

                var ballVisual = ballGo.GetComponent<SoccerBallVisualController>() ?? ballGo.AddComponent<SoccerBallVisualController>();
                ballVisual.useStripedSpinMaterial = true;
                ballVisual.ApplyMaterial();

                if (Camera.main != null && Camera.main.GetComponent<RuntimeCameraController>() == null)
                {
                    Camera.main.gameObject.AddComponent<RuntimeCameraController>();
                }

                var shotCtrl = Object.FindObjectOfType<SoccerShotController>();
                if (shotCtrl == null)
                {
                    var ctrlGo = new GameObject("GoalNet_ShotController");
                    shotCtrl = ctrlGo.AddComponent<SoccerShotController>();
                }
                shotCtrl.netSim = netSim;
                shotCtrl.netVisual = netVisual;
                shotCtrl.ballVisual = ballVisual;
                shotCtrl.ballRb = ballRb;
                shotCtrl.viewCamera = Camera.main;

                var report = new TelemetryReport
                {
                    timestampUtc = DateTime.UtcNow.ToString("O"),
                    unityVersion = Application.unityVersion
                };

                var presetsToRun = new List<GoalNetStylePreset>();
                if (string.Equals(req.preset, "MatchTight", StringComparison.OrdinalIgnoreCase))
                    presetsToRun.Add(GoalNetStylePreset.MatchTight);
                else if (string.Equals(req.preset, "FC26Plush", StringComparison.OrdinalIgnoreCase))
                    presetsToRun.Add(GoalNetStylePreset.FC26Plush);
                else if (string.Equals(req.preset, "StreetLoose", StringComparison.OrdinalIgnoreCase))
                    presetsToRun.Add(GoalNetStylePreset.StreetLoose);
                else
                {
                    presetsToRun.Add(GoalNetStylePreset.MatchTight);
                    presetsToRun.Add(GoalNetStylePreset.FC26Plush);
                    presetsToRun.Add(GoalNetStylePreset.StreetLoose);
                }

                ShotSpec[] shots = BuildBenchmarkShots();
                Physics.simulationMode = SimulationMode.Script;

                foreach (GoalNetStylePreset preset in presetsToRun)
                {
                    netSim.SetPreset(preset, true);
                    report.simVertexCount = netSim.SimVertexCount;
                    report.constraintCount = netSim.ConstraintCount;

                    foreach (ShotSpec shot in shots)
                    {
                        ShotTelemetry tel = RunAndRenderSingleShot(netSim, ballRb, preset, shot);
                        report.shots.Add(tel);
                    }
                }

                // Restore FixedUpdate simulation mode & neat ready state before saving scene
                Physics.simulationMode = SimulationMode.FixedUpdate;
                netSim.SetPreset(GoalNetStylePreset.FC26Plush, true);
                netSim.RestoreEditModeCleanState();
                ballGo.transform.SetPositionAndRotation(new Vector3(0f, 0.11f, -6.5f), Quaternion.identity);
                ballRb.position = new Vector3(0f, 0.11f, -6.5f);
                ballRb.rotation = Quaternion.identity;
                ballRb.velocity = Vector3.zero;
                ballRb.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                PositionMainCameraNice();
                if (Camera.main != null)
                {
                    var camCtrl = Camera.main.GetComponent<RuntimeCameraController>();
                    if (camCtrl != null) camCtrl.SyncAnglesFromTransform();
                }

                if (req.saveScene)
                {
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    EditorSceneManager.SaveScene(activeScene);
                }

                string telJson = JsonUtility.ToJson(report, true);
                File.WriteAllText(TelemetryPath, telJson);
                File.WriteAllText(RunCompletePath, $"{{\"status\":\"ok\",\"utc\":\"{DateTime.UtcNow:O}\",\"shotCount\":{report.shots.Count}}}");
                WriteHeartbeat("completed_ok");
                Debug.Log($"[GoalNetAutoHarness] Completed {report.shots.Count} benchmark shots. Telemetry written to {TelemetryPath}");
                return true;
            }
            catch (Exception ex)
            {
                File.WriteAllText(RunCompletePath, $"{{\"status\":\"error\",\"message\":\"{EscapeJson(ex.Message)}\"}}");
                WriteHeartbeat("error");
                Debug.LogError("[GoalNetAutoHarness] Exception: " + ex);
                return false;
            }
            finally
            {
                Physics.simulationMode = prevSimMode == SimulationMode.Script ? SimulationMode.FixedUpdate : prevSimMode;
                if (netSim != null)
                {
                    netSim.RestoreEditModeCleanState();
                }
                _isRunning = false;
            }
        }

        private static ShotSpec[] BuildBenchmarkShots()
        {
            return new[]
            {
                new ShotSpec
                {
                    name = "SlowChip_40kmh",
                    startPos = new Vector3(0f, 0.45f, -5.5f),
                    startVel = new Vector3(0f, 5.10f, 9.86f),
                    startAngVel = new Vector3(-28f, 10f, 0f)
                },
                new ShotSpec
                {
                    name = "MidDrive_90kmh",
                    startPos = new Vector3(0.35f, 0.35f, -7.0f),
                    startVel = new Vector3(-1.80f, 4.90f, 24.45f),
                    startAngVel = new Vector3(22f, 34f, 0f)
                },
                new ShotSpec
                {
                    name = "ClickShot_105kmh",
                    startPos = new Vector3(0f, 0.25f, -7.5f),
                    startVel = new Vector3(3.15f, 5.42f, 28.62f),
                    startAngVel = new Vector3(33.1f, -18.0f, 4.5f)
                },
                new ShotSpec
                {
                    name = "PowerBlast_150kmh",
                    startPos = new Vector3(0f, 1.15f, -5.0f),
                    startVel = new Vector3(0.60f, 1.70f, 41.63f),
                    startAngVel = new Vector3(36f, -18f, 8f)
                },
                new ShotSpec
                {
                    name = "TopCorner_125kmh",
                    startPos = new Vector3(-1.20f, 0.35f, -7.5f),
                    startVel = new Vector3(13.80f, 7.35f, 30.95f),
                    startAngVel = new Vector3(20f, -40f, 8f)
                },
                new ShotSpec
                {
                    name = "PostIn_110kmh",
                    startPos = new Vector3(-1.80f, 1.10f, -6.50f),
                    startVel = new Vector3(-8.06f, 1.53f, 29.43f),
                    startAngVel = new Vector3(18f, -8f, 0f)
                }
            };
        }

        private static ShotTelemetry RunAndRenderSingleShot(
            GoalNetSimulation netSim,
            Rigidbody ballRb,
            GoalNetStylePreset preset,
            ShotSpec shot)
        {
            const float dt = 0.01f;
            const int totalSteps = 220;

            var tel = new ShotTelemetry
            {
                preset = preset.ToString(),
                shotName = shot.name,
                launchSpeedKmh = shot.startVel.magnitude * 3.6f,
                firstContactStep = -1,
                peakPocketStep = 0
            };

            // Pass 1: Pure deterministic physics + telemetry pass
            PlaceBallReady(netSim, ballRb, shot.startPos, shot.startVel, shot.startAngVel);

            double stepSum = 0;
            float maxStep = 0f;
            float impactSpeed = 0f;
            float[] speedByStep = new float[totalSteps];
            bool prevVelXNeg = shot.startVel.x < -1f;

            for (int step = 0; step < totalSteps; step++)
            {
                Vector3 preVel = ballRb.velocity;
                Physics.Simulate(dt);
                netSim.StepSimulation(dt);

                float stepMs = netSim.LastStepTimeMs;
                stepSum += stepMs;
                if (stepMs > maxStep) maxStep = stepMs;

                Vector3 bp = ballRb.position;
                Vector3 bv = ballRb.velocity;
                float spd = bv.magnitude;
                speedByStep[step] = spd;

                // Detect goal frame ricochet (close to left/right post or crossbar, or sharp X bounce near mouth)
                float dLeftPost = DistancePointToSegment(bp, new Vector3(-3.718f, 0f, 0.006f), new Vector3(-3.718f, 2.50f, 0.006f));
                float dRightPost = DistancePointToSegment(bp, new Vector3(3.718f, 0f, 0.006f), new Vector3(3.718f, 2.50f, 0.006f));
                float dCrossbar = DistancePointToSegment(bp, new Vector3(-3.718f, 2.50f, 0.006f), new Vector3(3.718f, 2.50f, 0.006f));
                if (Mathf.Min(dLeftPost, Mathf.Min(dRightPost, dCrossbar)) < 0.21f ||
                    (prevVelXNeg && bv.x > 1.0f && Mathf.Abs(bp.z) < 0.35f))
                {
                    tel.hitGoalFrame = true;
                }

                if (netSim.LastHadContact)
                {
                    if (!tel.hitNet)
                    {
                        tel.hitNet = true;
                        tel.firstContactStep = step;
                        impactSpeed = preVel.magnitude;
                    }
                    if (netSim.LastBallPocketDepthM > tel.maxPocketDepthM)
                    {
                        tel.maxPocketDepthM = netSim.LastBallPocketDepthM;
                        tel.peakPocketStep = step;
                    }
                }

                if (netSim.LastMaxRestDisplacementM > tel.maxRestDispM)
                    tel.maxRestDispM = netSim.LastMaxRestDisplacementM;
                if (netSim.LastMaxEdgeStrain > tel.maxEdgeStrain)
                    tel.maxEdgeStrain = netSim.LastMaxEdgeStrain;
                if (netSim.LastHasNaN)
                    tel.hasNaN = true;
                if (netSim.LastBurstNativeActive)
                    tel.burstNativeActive = true;
                if (netSim.CheckBallTunneled(bp))
                    tel.tunnelingDetected = true;
            }

            tel.avgStepTimeMs = (float)(stepSum / totalSteps);
            tel.maxStepTimeMs = maxStep;
            tel.impactSpeedMs = impactSpeed;

            if (tel.firstContactStep >= 0)
            {
                int checkIdx = Mathf.Min(totalSteps - 1, tel.firstContactStep + 15);
                tel.reboundSpeedMs = speedByStep[checkIdx];
                tel.reboundSpeedRatio = impactSpeed > 1e-4f ? tel.reboundSpeedMs / impactSpeed : 0f;
            }

            tel.finalBallPos = ballRb.position;
            tel.settledInsideGoal =
                !tel.tunnelingDetected &&
                tel.finalBallPos.z > 0.02f && tel.finalBallPos.z < 2.75f &&
                Mathf.Abs(tel.finalBallPos.x) < 3.72f &&
                tel.finalBallPos.y < 0.35f;

            // Compute 8 milestone frames centered on impact & peak pocket
            int fc = tel.firstContactStep >= 0 ? tel.firstContactStep : 30;
            int pp = tel.peakPocketStep > fc ? tel.peakPocketStep : Mathf.Min(totalSteps - 1, fc + 8);
            int[] milestones = new int[]
            {
                Mathf.Max(0, fc - 12),
                Mathf.Max(0, fc - 3),
                fc,
                (fc + pp) / 2,
                pp,
                Mathf.Min(totalSteps - 1, pp + 6),
                Mathf.Min(totalSteps - 1, pp + 25),
                180
            };

            // Ensure monotonic non-decreasing steps for clean visual timeline
            for (int i = 1; i < milestones.Length; i++)
            {
                if (milestones[i] < milestones[i - 1]) milestones[i] = milestones[i - 1];
            }

            // Pass 2: Dual-camera 8-frame strip rendering
            string stripFile = Path.Combine(OutputDir, $"shot_{preset}_{shot.name}_strip.png");
            RenderDualCameraStrip(netSim, ballRb, shot, totalSteps, dt, milestones, stripFile);
            tel.stripImagePath = stripFile;
            return tel;
        }

        private static void RenderDualCameraStrip(
            GoalNetSimulation netSim,
            Rigidbody ballRb,
            ShotSpec shot,
            int totalSteps,
            float dt,
            int[] milestones,
            string outPngPath)
        {
            const int tileW = 384;
            const int tileH = 288;
            const int cols = 8;
            const int rows = 2;

            var rt = new RenderTexture(tileW, tileH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var texTile = new Texture2D(tileW, tileH, TextureFormat.RGBA32, false);
            var atlas = new Texture2D(tileW * cols, tileH * rows, TextureFormat.RGBA32, false);

            var sideCamGo = new GameObject("__HarnessSideCam");
            var sideCam = sideCamGo.AddComponent<Camera>();
            sideCam.fieldOfView = 42f;
            sideCam.nearClipPlane = 0.1f;
            sideCam.farClipPlane = 100f;
            sideCam.transform.position = new Vector3(5.8f, 1.40f, 1.75f);
            sideCam.transform.LookAt(new Vector3(0f, 1.25f, 1.85f));
            sideCam.targetTexture = rt;

            var qtrCamGo = new GameObject("__HarnessQtrCam");
            var qtrCam = qtrCamGo.AddComponent<Camera>();
            qtrCam.fieldOfView = 48f;
            qtrCam.nearClipPlane = 0.1f;
            qtrCam.farClipPlane = 100f;
            qtrCam.transform.position = new Vector3(-5.2f, 3.0f, -4.4f);
            qtrCam.transform.LookAt(new Vector3(0.2f, 1.20f, 1.40f));
            qtrCam.targetTexture = rt;

            RenderTexture prevActive = RenderTexture.active;
            try
            {
                PlaceBallReady(netSim, ballRb, shot.startPos, shot.startVel, shot.startAngVel);
                int nextMilestoneIdx = 0;

                for (int step = 0; step < totalSteps && nextMilestoneIdx < cols; step++)
                {
                    Physics.Simulate(dt);
                    netSim.StepSimulation(dt);

                    while (nextMilestoneIdx < cols && step == milestones[nextMilestoneIdx])
                    {
                        // Top row in PNG (y = tileH .. 2*tileH - 1): Side Profile View
                        // Bottom row in PNG (y = 0 .. tileH - 1): Rear-Quarter Stadium View
                        RenderToAtlas(sideCam, rt, texTile, atlas, nextMilestoneIdx * tileW, tileH);
                        RenderToAtlas(qtrCam, rt, texTile, atlas, nextMilestoneIdx * tileW, 0);
                        nextMilestoneIdx++;
                    }
                }

                // Draw thin dark grid separator lines
                Color32 sep = new Color32(25, 25, 25, 255);
                for (int x = 0; x < atlas.width; x++)
                {
                    atlas.SetPixel(x, tileH, sep);
                    atlas.SetPixel(x, tileH - 1, sep);
                }
                for (int c = 1; c < cols; c++)
                {
                    int gx = c * tileW;
                    for (int y = 0; y < atlas.height; y++)
                    {
                        atlas.SetPixel(gx, y, sep);
                    }
                }

                atlas.Apply(false);
                File.WriteAllBytes(outPngPath, atlas.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(sideCamGo);
                Object.DestroyImmediate(qtrCamGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(texTile);
                Object.DestroyImmediate(atlas);
            }
        }

        private static void RenderToAtlas(Camera cam, RenderTexture rt, Texture2D tile, Texture2D atlas, int dstX, int dstY)
        {
            cam.Render();
            RenderTexture.active = rt;
            tile.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tile.Apply(false);
            atlas.SetPixels(dstX, dstY, rt.width, rt.height, tile.GetPixels());
        }

        private static void PlaceBallReady(GoalNetSimulation netSim, Rigidbody ballRb, Vector3 pos, Vector3 vel, Vector3 angVel)
        {
            netSim.ResetNetToRestPose();
            netSim.NotifyBallTeleported(pos);
            ballRb.position = pos;
            ballRb.rotation = Quaternion.identity;
            ballRb.velocity = vel;
            ballRb.angularVelocity = angVel;
            Physics.SyncTransforms();
        }

        private static void PositionMainCameraNice()
        {
            if (Camera.main == null) return;
            Camera.main.transform.position = new Vector3(-2.2f, 2.1f, -8.5f);
            Camera.main.transform.LookAt(new Vector3(0f, 1.25f, 1.2f));
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float denom = ab.sqrMagnitude;
            float t = denom > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / denom) : 0f;
            return Vector3.Distance(p, a + t * ab);
        }

        private static string EscapeJson(string s)
        {
            return (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
