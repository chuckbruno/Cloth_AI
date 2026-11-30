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
    /// Deterministic 30fps Cinema Showcase Frame Renderer for FC26 Pitch Turf Pro.
    /// Renders 4 photorealistic grass showcase clips (Wide-to-Macro Crane Dive,
    /// Macro Grass & Goal Net Shadows, Ball Bounce/Roll Shadow & Trampling, and
    /// Stadium Orbit View-Angle Turf Sheen) at either 480p (854x480, 2x SSAA) or
    /// 1080p (1920x1080, 1.5x SSAA) for H.264 MP4 encoding.
    /// </summary>
    public static class FC26ShowcaseVideoRecorder
    {
        public const int TargetFps = 30;
        public const string BaseFramesOutputFolder = "Logs/FC26_VideoFrames";

        private static readonly int PropUseCustomTime = Shader.PropertyToID("_FC26_UseCustomTime");
        private static readonly int PropCustomTimeSeconds = Shader.PropertyToID("_FC26_CustomTimeSeconds");

        [MenuItem("Tools/FC26 Pitch Turf Pro/Record 4-Clip Grass Showcase Frames (480p 30fps Preview)", priority = 25)]
        public static void RenderPreview480p()
        {
            RenderAllShowcaseClips(854, 480, 2.0f, "480p");
        }

        [MenuItem("Tools/FC26 Pitch Turf Pro/Record 4-Clip Grass Showcase Frames (1080p 30fps Full HD)", priority = 26)]
        public static void RenderFullHD1080p()
        {
            RenderAllShowcaseClips(1920, 1080, 1.5f, "1080p");
        }

        public static void RenderAllShowcaseClips(int outWidth, int outHeight, float ssaaMultiplier, string profileTag)
        {
            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();
            EnsureHighFidelityUrpPipeline();

            string demoFull = Path.Combine(Directory.GetCurrentDirectory(), FC26PitchSetupWizardWindow.DemoScenePath);
            if (File.Exists(demoFull))
            {
                EditorSceneManager.OpenScene(FC26PitchSetupWizardWindow.DemoScenePath, OpenSceneMode.Single);
            }
            else
            {
                FC26PitchSetupWizardWindow.BuildFC26StadiumDemoScene();
            }

            var pitch = UnityEngine.Object.FindObjectOfType<FC26PitchController>();
            if (pitch == null)
            {
                FC26PitchSetupWizardWindow.BuildFC26StadiumDemoScene();
                pitch = UnityEngine.Object.FindObjectOfType<FC26PitchController>();
            }

            if (pitch == null)
            {
                Debug.LogError("[FC26VideoRecorder] Failed to locate or build FC26PitchController.");
                return;
            }

            // Configure Ultra Cinema grass density + soft translucent blade shadows for maximum realism
            FC26GrassQualityPreset prevPreset = pitch.qualityPreset;
            float prevDensity = pitch.grassDensityMultiplier;
            bool prevCastShadows = pitch.castGrassBladeShadows;
            float prevShadowOp = pitch.grassBladeShadowOpacity;

            pitch.qualityPreset = FC26GrassQualityPreset.Ultra_FC26Cinema;
            pitch.grassDensityMultiplier = 1.24f;
            pitch.castGrassBladeShadows = true;
            pitch.grassBladeShadowOpacity = 0.42f;
            pitch.TryAutoBindDefaultTurfTextures();
            pitch.ApplyColorThemeIfPreset();
            pitch.RebuildPitchGround(forceRebuildMesh: false);
            pitch.RebuildProceduralTuftMesh();
            pitch.SyncAllMaterialProperties();

            // Locate Match Soccer Ball for dynamic shadow & trampling choreography
            Transform ballTr = null;
            var showcase = UnityEngine.Object.FindObjectOfType<FC26StadiumCameraShowcase>();
            if (showcase != null && showcase.soccerBallTransform != null)
            {
                ballTr = showcase.soccerBallTransform;
            }
            else
            {
                GameObject foundBall = GameObject.Find("SoccerBall_Match");
                if (foundBall != null) ballTr = foundBall.transform;
            }

            Vector3 origBallPos = ballTr != null ? ballTr.position : new Vector3(0.55f, 0.11f, 41.9f);
            Quaternion origBallRot = ballTr != null ? ballTr.rotation : Quaternion.identity;
            if (ballTr != null && !pitch.customTrampleTargets.Contains(ballTr))
            {
                pitch.customTrampleTargets.Add(ballTr);
            }

            // Build temporary broadcast stadium surround (track + perimeter LED boards) so wide shots have zero grey void
            GameObject tempStadiumBackdrop = CreateTemporaryStadiumPerimeterBackdrop(pitch.transform, pitch.pitchWidth, pitch.pitchLength, out Material[] tempBackdropMats);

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
            RenderSettings.fogDensity = 0.0012f;

            string rootOutDir = Path.Combine(Directory.GetCurrentDirectory(), BaseFramesOutputFolder, profileTag);
            if (Directory.Exists(rootOutDir))
            {
                Directory.Delete(rootOutDir, true);
            }
            Directory.CreateDirectory(rootOutDir);

            var camGo = new GameObject("__FC26_CinemaVideoCamera")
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

            var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderShadows = true;
            urpCamData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCamData.antialiasingQuality = AntialiasingQuality.High;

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

            Shader.SetGlobalFloat(PropUseCustomTime, 1.0f);

            try
            {
                // =========================================================================
                // CLIP 01: Wide Broadcast Overview -> Smooth Crane Dive to Macro Grass & Ball
                //          (6.5s = 195 frames @ 30fps, including 0.9s macro hero linger!)
                // =========================================================================
                RenderClip01_WideToMacroCraneDive(cam, rtHi, rtOut, readTex, pitch, ballTr,
                    Path.Combine(rootOutDir, "01_WideToMacro_CraneDive"), 195);

                // =========================================================================
                // CLIP 02: Macro Low Slider — Grass Self-Shadows, Breeze & Goal Net Shadow
                //          (5.0s = 150 frames @ 30fps)
                // =========================================================================
                RenderClip02_MacroGrassAndNetShadows(cam, rtHi, rtOut, readTex, pitch, ballTr,
                    Path.Combine(rootOutDir, "02_Macro_GrassAndNetShadows"), 150);

                // =========================================================================
                // CLIP 03: Dynamic Ball Bounce & Roll — Cast Shadow on 3D Grass + Trampling
                //          (5.5s = 165 frames @ 30fps)
                // =========================================================================
                RenderClip03_BallBounceRollShadowAndTrample(cam, rtHi, rtOut, readTex, pitch, ballTr,
                    Path.Combine(rootOutDir, "03_BallBounceRoll_ShadowAndTrample"), 165);

                // =========================================================================
                // CLIP 04: Broadcast & Mid-Height Orbit — View-Angle Grass Grain Shift
                //          (5.5s = 165 frames @ 30fps)
                // =========================================================================
                RenderClip04_StadiumOrbitAnisoTurfFlow(cam, rtHi, rtOut, readTex, pitch, ballTr,
                    Path.Combine(rootOutDir, "04_BroadcastOrbit_AnisoTurfFlow"), 165);

                File.WriteAllText(Path.Combine(rootOutDir, "render_complete.txt"),
                    $"{profileTag}|{outWidth}x{outHeight}|{TargetFps}fps|{DateTime.Now:O}");
                Debug.Log($"[FC26VideoRecorder] Successfully rendered 4 clips ({profileTag}, {outWidth}x{outHeight} @ {TargetFps}fps) to: {rootOutDir}");
            }
            finally
            {
                Shader.SetGlobalFloat(PropUseCustomTime, 0.0f);

                if (ballTr != null)
                {
                    ballTr.position = origBallPos;
                    ballTr.rotation = origBallRot;
                }

                pitch.qualityPreset = prevPreset;
                pitch.grassDensityMultiplier = prevDensity;
                pitch.castGrassBladeShadows = prevCastShadows;
                pitch.grassBladeShadowOpacity = prevShadowOp;
                pitch.SyncAllMaterialProperties();

                RenderSettings.skybox = prevSkybox;
                RenderSettings.fog = prevFog;
                RenderSettings.fogMode = prevFogMode;
                RenderSettings.fogColor = prevFogCol;
                RenderSettings.fogDensity = prevFogDensity;

                if (tempStadiumBackdrop != null) UnityEngine.Object.DestroyImmediate(tempStadiumBackdrop);
                if (tempBackdropMats != null)
                {
                    for (int i = 0; i < tempBackdropMats.Length; i++)
                    {
                        if (tempBackdropMats[i] != null) UnityEngine.Object.DestroyImmediate(tempBackdropMats[i]);
                    }
                }
                if (tempSkyMat != null) UnityEngine.Object.DestroyImmediate(tempSkyMat);
                UnityEngine.Object.DestroyImmediate(readTex);
                RenderTexture.ReleaseTemporary(rtHi);
                RenderTexture.ReleaseTemporary(rtOut);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static GameObject CreateTemporaryStadiumPerimeterBackdrop(
            Transform pitchTr, float pitchW, float pitchL, out Material[] createdMats)
        {
            var root = new GameObject("__FC26_TempStadiumBackdrop")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            root.transform.position = pitchTr.position;
            root.transform.rotation = pitchTr.rotation;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            Material trackMat = CreateTempLitMat(lit, new Color(0.50f, 0.31f, 0.27f, 1f), 0.12f);
            Material boardBlueMat = CreateTempLitMat(lit, new Color(0.09f, 0.24f, 0.56f, 1f), 0.35f);
            Material boardTrimMat = CreateTempLitMat(lit, new Color(0.92f, 0.94f, 0.97f, 1f), 0.45f);
            Material concourseMat = CreateTempLitMat(lit, new Color(0.20f, 0.23f, 0.27f, 1f), 0.15f);
            createdMats = new[] { trackMat, boardBlueMat, boardTrimMat, concourseMat };

            // Outer athletic track ground plane below pitch apron (eliminates grey skybox void in broadcast wide shots!)
            SpawnBackdropBox(root.transform, "TrackPlane", new Vector3(0f, -0.09f, 0f), new Vector3(380f, 0.12f, 420f), trackMat, false);

            // FIFA / Broadcast style royal-blue perimeter LED boards just outside the grass apron
            float bx = pitchW * 0.5f + 5.6f; // ±39.6m
            float bz = pitchL * 0.5f + 5.8f; // ±58.3m
            float boardH = 0.96f;

            // East & West touchline LED boards + white top trim
            SpawnBackdropBox(root.transform, "Board_West", new Vector3(-bx, boardH * 0.5f, 0f), new Vector3(0.14f, boardH, bz * 2f), boardBlueMat, true);
            SpawnBackdropBox(root.transform, "Trim_West", new Vector3(-bx, boardH + 0.03f, 0f), new Vector3(0.16f, 0.06f, bz * 2f), boardTrimMat, false);

            SpawnBackdropBox(root.transform, "Board_East", new Vector3(bx, boardH * 0.5f, 0f), new Vector3(0.14f, boardH, bz * 2f), boardBlueMat, true);
            SpawnBackdropBox(root.transform, "Trim_East", new Vector3(bx, boardH + 0.03f, 0f), new Vector3(0.16f, 0.06f, bz * 2f), boardTrimMat, false);

            // North & South behind-goal LED boards + white top trim
            SpawnBackdropBox(root.transform, "Board_North", new Vector3(0f, boardH * 0.5f, bz), new Vector3(bx * 2f, boardH, 0.14f), boardBlueMat, true);
            SpawnBackdropBox(root.transform, "Trim_North", new Vector3(0f, boardH + 0.03f, bz), new Vector3(bx * 2f, 0.06f, 0.16f), boardTrimMat, false);

            SpawnBackdropBox(root.transform, "Board_South", new Vector3(0f, boardH * 0.5f, -bz), new Vector3(bx * 2f, boardH, 0.14f), boardBlueMat, true);
            SpawnBackdropBox(root.transform, "Trim_South", new Vector3(0f, boardH + 0.03f, -bz), new Vector3(bx * 2f, 0.06f, 0.16f), boardTrimMat, false);

            // Low outer stadium concourse wall beyond the running track (~18m behind LED boards)
            float wx = bx + 18f;
            float wz = bz + 18f;
            SpawnBackdropBox(root.transform, "Wall_West", new Vector3(-wx, 1.4f, 0f), new Vector3(1.2f, 2.8f, wz * 2f), concourseMat, false);
            SpawnBackdropBox(root.transform, "Wall_East", new Vector3(wx, 1.4f, 0f), new Vector3(1.2f, 2.8f, wz * 2f), concourseMat, false);
            SpawnBackdropBox(root.transform, "Wall_North", new Vector3(0f, 1.4f, wz), new Vector3(wx * 2f, 2.8f, 1.2f), concourseMat, false);
            SpawnBackdropBox(root.transform, "Wall_South", new Vector3(0f, 1.4f, -wz), new Vector3(wx * 2f, 2.8f, 1.2f), concourseMat, false);

            return root;
        }

        private static Material CreateTempLitMat(Shader shader, Color col, float smoothness)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.color = col;
            return m;
        }

        private static void SpawnBackdropBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadow)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void RenderClip01_WideToMacroCraneDive(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26PitchController pitch, Transform ballTr, string clipDir, int totalFrames)
        {
            Directory.CreateDirectory(clipDir);

            // Place match ball beside the North Penalty Spot (Z = +41.5m)
            Vector3 ballRestLocal = new Vector3(0.34f, 0.11f, 41.52f);
            if (ballTr != null)
            {
                ballTr.position = pitch.transform.TransformPoint(ballRestLocal);
                ballTr.rotation = Quaternion.Euler(18f, -35f, 12f);
            }

            // Telephoto EA FC broadcast start -> midfield swoop -> ultra-close macro grass beside ball + 0.9s hero linger!
            Vector3 p0 = pitch.transform.TransformPoint(new Vector3(-24.5f, 16.8f, -2.0f));
            Vector3 p1 = pitch.transform.TransformPoint(new Vector3(-9.2f, 4.4f, 21.0f));
            Vector3 p2 = pitch.transform.TransformPoint(new Vector3(-2.1f, 0.72f, 37.2f));
            Vector3 p3 = pitch.transform.TransformPoint(new Vector3(-0.54f, 0.20f, 40.74f));

            Vector3 l0 = pitch.transform.TransformPoint(new Vector3(3.5f, 0.10f, 27.5f));
            Vector3 l1 = pitch.transform.TransformPoint(new Vector3(0.8f, 0.15f, 38.5f));
            Vector3 l2 = pitch.transform.TransformPoint(new Vector3(0.32f, 0.11f, 41.45f));
            Vector3 l3 = pitch.transform.TransformPoint(new Vector3(0.26f, 0.09f, 41.68f));

            int travelFrames = totalFrames - 26; // Last ~0.87s gently settles & lingers on swaying macro grass!

            for (int f = 0; f < totalFrames; f++)
            {
                float timeSec = f / (float)TargetFps;
                Shader.SetGlobalFloat(PropCustomTimeSeconds, timeSec);

                float u = Mathf.Clamp01(f / (float)travelFrames);
                float s = SmoothStep5(u);

                // Tiny organic cinema breathing drift during the final hero hold
                float holdFrac = Mathf.Clamp01((f - travelFrames + 12) / 38f);
                Vector3 microDrift = new Vector3(SmoothStep3(holdFrac) * 0.05f, 0f, SmoothStep3(holdFrac) * 0.04f);

                Vector3 camPos = EvalCubicBezier(p0, p1, p2, p3, s) + pitch.transform.TransformVector(microDrift);
                camPos.y = Mathf.Max(0.18f, camPos.y);
                Vector3 lookAt = EvalCubicBezier(l0, l1, l2, l3, s);
                float fov = Mathf.Lerp(34.5f, 37.5f, s);

                cam.transform.position = camPos;
                cam.transform.LookAt(lookAt);
                cam.fieldOfView = fov;

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip02_MacroGrassAndNetShadows(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26PitchController pitch, Transform ballTr, string clipDir, int totalFrames)
        {
            Directory.CreateDirectory(clipDir);

            // South Goal is at (0, 0, -52.5): sun casts crisp goalpost, crossbar & woven 3D net shadow
            // forward (+Z) onto the 6-yard-box grass (-52.3m .. -50.0m)!
            if (ballTr != null)
            {
                ballTr.position = pitch.transform.TransformPoint(new Vector3(-2.15f, 0.11f, -50.85f));
                ballTr.rotation = Quaternion.Euler(-24f, 52f, 15f);
            }

            Vector3 pStart = pitch.transform.TransformPoint(new Vector3(-4.55f, 0.23f, -49.15f));
            Vector3 pMid   = pitch.transform.TransformPoint(new Vector3(-3.60f, 0.21f, -49.58f));
            Vector3 pEnd   = pitch.transform.TransformPoint(new Vector3(-2.65f, 0.25f, -49.92f));

            Vector3 lStart = pitch.transform.TransformPoint(new Vector3(-1.65f, 0.12f, -51.40f));
            Vector3 lMid   = pitch.transform.TransformPoint(new Vector3(-1.28f, 0.13f, -51.62f));
            Vector3 lEnd   = pitch.transform.TransformPoint(new Vector3(-0.90f, 0.14f, -51.82f));

            for (int f = 0; f < totalFrames; f++)
            {
                float timeSec = 10.0f + f / (float)TargetFps;
                Shader.SetGlobalFloat(PropCustomTimeSeconds, timeSec);

                float u = f / (float)(totalFrames - 1);
                float s = Mathf.Lerp(u, SmoothStep3(u), 0.55f);

                Vector3 camPos = EvalQuadBezier(pStart, pMid, pEnd, s);
                Vector3 lookAt = EvalQuadBezier(lStart, lMid, lEnd, s);

                cam.transform.position = camPos;
                cam.transform.LookAt(lookAt);
                cam.fieldOfView = 36.5f;

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip03_BallBounceRollShadowAndTrample(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26PitchController pitch, Transform ballTr, string clipDir, int totalFrames)
        {
            Directory.CreateDirectory(clipDir);

            // Sub-stepped physical simulation of a FIFA match ball (R = 0.11m) dropping cleanly inside frame,
            // bouncing 4 times with turf damping, and rolling smoothly across the penalty-box chalk line (Z = 36.0m)!
            const float ballRadius = 0.11f;
            const float gravity = 9.81f;
            const float restitution = 0.56f;
            const float airDrag = 0.10f;
            const float rollDecel = 0.38f;

            Vector3 ballLocalPos = new Vector3(1.32f, 0.72f, 34.25f);
            Vector3 ballVel = new Vector3(-0.22f, -0.10f, 1.88f);
            Quaternion ballRot = Quaternion.identity;

            const int subStepsPerFrame = 10;
            float subDt = (1.0f / TargetFps) / subStepsPerFrame;

            Vector3 smoothedTrackTarget = new Vector3(ballLocalPos.x - 0.10f, 0.34f, ballLocalPos.z + 0.15f);

            for (int f = 0; f < totalFrames; f++)
            {
                float timeSec = 25.0f + f / (float)TargetFps;
                Shader.SetGlobalFloat(PropCustomTimeSeconds, timeSec);

                if (f > 0)
                {
                    for (int step = 0; step < subStepsPerFrame; step++)
                    {
                        ballVel.y -= gravity * subDt;
                        ballVel.x *= (1.0f - airDrag * subDt);
                        ballVel.z *= (1.0f - airDrag * subDt);

                        ballLocalPos += ballVel * subDt;

                        if (ballLocalPos.y <= ballRadius)
                        {
                            ballLocalPos.y = ballRadius;
                            if (ballVel.y < -0.20f)
                            {
                                ballVel.y = -ballVel.y * restitution;
                                ballVel.x *= 0.93f;
                                ballVel.z *= 0.93f;
                            }
                            else
                            {
                                ballVel.y = 0f;
                                Vector2 horiz = new Vector2(ballVel.x, ballVel.z);
                                float spd = horiz.magnitude;
                                if (spd > 0.001f)
                                {
                                    float newSpd = Mathf.Max(0f, spd - rollDecel * subDt);
                                    horiz = horiz * (newSpd / spd);
                                    ballVel.x = horiz.x;
                                    ballVel.z = horiz.y;
                                }
                            }
                        }

                        Vector3 horizDisp = new Vector3(ballVel.x, 0f, ballVel.z) * subDt;
                        float distMoved = horizDisp.magnitude;
                        if (distMoved > 1e-5f)
                        {
                            Vector3 rollAxis = Vector3.Cross(Vector3.up, horizDisp.normalized);
                            float deg = (distMoved / ballRadius) * Mathf.Rad2Deg;
                            ballRot = Quaternion.AngleAxis(deg, rollAxis) * ballRot;
                        }
                    }
                }

                if (ballTr != null)
                {
                    ballTr.position = pitch.transform.TransformPoint(ballLocalPos);
                    ballTr.rotation = ballRot;
                }

                Vector3 desiredTarget = new Vector3(
                    ballLocalPos.x - 0.10f,
                    Mathf.Lerp(0.11f, ballLocalPos.y, 0.45f),
                    ballLocalPos.z + 0.16f);
                smoothedTrackTarget = (f == 0) ? desiredTarget : Vector3.Lerp(smoothedTrackTarget, desiredTarget, 0.18f);

                float u = f / (float)(totalFrames - 1);
                float s = SmoothStep3(u);

                Vector3 camOffset = Vector3.Lerp(
                    new Vector3(-1.35f, 0.38f, -1.42f),
                    new Vector3(-0.76f, 0.21f, -0.90f),
                    s);

                Vector3 camWorldPos = pitch.transform.TransformPoint(
                    new Vector3(smoothedTrackTarget.x, 0f, smoothedTrackTarget.z) + camOffset);
                Vector3 lookWorld = pitch.transform.TransformPoint(smoothedTrackTarget);

                cam.transform.position = camWorldPos;
                cam.transform.LookAt(lookWorld);
                cam.fieldOfView = Mathf.Lerp(40f, 37f, s);

                CaptureSingleFrame(cam, rtHi, rtOut, readTex, clipDir, f);
            }
        }

        private static void RenderClip04_StadiumOrbitAnisoTurfFlow(
            Camera cam, RenderTexture rtHi, RenderTexture rtOut, Texture2D readTex,
            FC26PitchController pitch, Transform ballTr, string clipDir, int totalFrames)
        {
            Directory.CreateDirectory(clipDir);

            if (ballTr != null)
            {
                ballTr.position = pitch.transform.TransformPoint(new Vector3(0.0f, 0.11f, -41.5f));
                ballTr.rotation = Quaternion.identity;
            }

            // Telephoto 96-degree broadcast spidercam orbital sweep around South half & penalty area:
            // Fills frame with lush turf, perimeter LED boards, mowing stripes, non-repeating macro spots,
            // goal shadow, and dynamic view-angle-dependent grass fiber light/dark color shift!
            Vector3 pivotLocal = new Vector3(0.0f, 0.10f, -31.0f);

            for (int f = 0; f < totalFrames; f++)
            {
                float timeSec = 40.0f + f / (float)TargetFps;
                Shader.SetGlobalFloat(PropCustomTimeSeconds, timeSec);

                float u = f / (float)(totalFrames - 1);
                float s = Mathf.Lerp(u, SmoothStep3(u), 0.45f);

                float angleDeg = Mathf.Lerp(-48f, 48f, s);
                float rad = angleDeg * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(26.0f, 18.5f, s);
                float height = Mathf.Lerp(12.2f, 5.2f, s);

                Vector3 camLocal = new Vector3(
                    pivotLocal.x + Mathf.Sin(rad) * radius,
                    height,
                    pivotLocal.z + Mathf.Cos(rad) * radius);

                Vector3 lookLocal = Vector3.Lerp(
                    new Vector3(1.0f, 0.0f, -33.5f),
                    new Vector3(-1.0f, 0.1f, -40.5f),
                    s);

                cam.transform.position = pitch.transform.TransformPoint(camLocal);
                cam.transform.LookAt(pitch.transform.TransformPoint(lookLocal));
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

        private static Vector3 EvalQuadBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * p1 + t * t * p2;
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
