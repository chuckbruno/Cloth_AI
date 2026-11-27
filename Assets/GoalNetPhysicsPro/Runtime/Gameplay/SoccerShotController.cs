using UnityEngine;

namespace GoalNetPhysicsPro
{
    public enum FreeKickCurveStyle
    {
        AutoBanana = 0,
        LeftCurl = 1,
        RightCurl = 2,
        KnuckleDip = 3
    }

    public class SoccerShotController : MonoBehaviour
    {
        [Header("Scene References (Auto-Discovered if Empty)")]
        public GoalNetSimulation netSim;
        public GoalNetVisualController netVisual;
        public SoccerBallVisualController ballVisual;
        public SoccerBallTrailController ballTrail;
        public Rigidbody ballRb;
        public Camera viewCamera;

        [Header("Interactive Click-Shot Settings")]
        [Tooltip("Launch speed (km/h) for Left-Mouse-Button shots (adjust live with - / = keys).")]
        public float clickShotSpeedKmh = 108f;
        [Tooltip("Angular spin magnitude (rad/s) applied on close-range shots.")]
        public float clickSpinStrengthRadSec = 46f;
        [Tooltip("If false, consecutive shots preserve live net wave momentum; press R to reset.")]
        public bool resetNetOnEachShot = false;
        [Tooltip("Display the interactive debug HUD overlay in top-left corner.")]
        public bool showOnScreenHud = true;

        [Header("Long-Range Banana Free-Kick Mode [K / 6-8]")]
        public bool freeKickClickMode = false;
        public FreeKickCurveStyle freeKickCurveStyle = FreeKickCurveStyle.AutoBanana;
        public float freeKickDistanceM = 23.8f;
        public float freeKickSpinRadSec = 84f;
        public float freeKickMagnusBoost = 1.95f;

        private string _lastShotLabel = "Ready (Press 1-8 or Left-Click Goal)";
        private float _peakPocketThisShot;
        private bool _slowMotionActive;
        private readonly Rect _hudRect = new Rect(14, 14, 620, 240);

        private void Start()
        {
            if (netSim == null) netSim = FindObjectOfType<GoalNetSimulation>();
            if (netVisual == null && netSim != null) netVisual = netSim.GetComponent<GoalNetVisualController>();
            if (ballRb == null && netSim != null) ballRb = netSim.ballRigidbody;
            if (ballRb == null)
            {
                var ballGen = FindObjectOfType<ProceduralSoccerBallGenerator>();
                if (ballGen != null) ballRb = ballGen.GetComponent<Rigidbody>();
            }
            if (ballVisual == null && ballRb != null)
            {
                ballVisual = ballRb.GetComponent<SoccerBallVisualController>() ?? ballRb.gameObject.AddComponent<SoccerBallVisualController>();
            }
            if (ballVisual != null) ballVisual.ApplyMaterial();

            if (ballTrail == null && ballRb != null)
            {
                ballTrail = ballRb.GetComponent<SoccerBallTrailController>() ?? ballRb.gameObject.AddComponent<SoccerBallTrailController>();
            }
            if (ballTrail != null)
            {
                ballTrail.SetNetSimReference(netSim);
                ballTrail.EnsureMaterialsReady();
            }

            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null && viewCamera.GetComponent<RuntimeCameraController>() == null)
            {
                var cc = viewCamera.gameObject.AddComponent<RuntimeCameraController>();
                if (netSim != null) cc.targetGoalTransform = netSim.transform;
            }
        }

        private void OnDisable()
        {
            if (_slowMotionActive)
            {
                Time.timeScale = 1.0f;
                _slowMotionActive = false;
            }
        }

        private Transform GoalTx => netSim != null ? netSim.transform : transform;
        private float HalfGoalW => netSim != null ? netSim.EffectiveGoalWidth * 0.5f : 3.66f;
        private float GoalH => netSim != null ? netSim.EffectiveGoalHeight : 2.44f;

        private Vector3 GoalToWorld(Vector3 localPt) => GoalTx.TransformPoint(localPt);
        private Vector3 GoalDirToWorld(Vector3 localDir) => GoalTx.TransformDirection(localDir);

        private void Update()
        {
            if (netSim != null && netSim.LastBallPocketDepthM > _peakPocketThisShot)
            {
                _peakPocketThisShot = netSim.LastBallPocketDepthM;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1)) FirePresetShot(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) FirePresetShot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) FirePresetShot(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) FirePresetShot(3);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) FirePresetShot(4);
            else if (Input.GetKeyDown(KeyCode.Alpha6)) FirePresetShot(5);
            else if (Input.GetKeyDown(KeyCode.Alpha7)) FirePresetShot(6);
            else if (Input.GetKeyDown(KeyCode.Alpha8)) FirePresetShot(7);
            else if (Input.GetKeyDown(KeyCode.K))
            {
                freeKickClickMode = !freeKickClickMode;
                if (viewCamera == null) viewCamera = Camera.main;
                var camCtrl = viewCamera != null ? viewCamera.GetComponent<RuntimeCameraController>() : null;
                if (camCtrl != null)
                {
                    if (freeKickClickMode)
                        camCtrl.SetBookmarkView(new Vector3(-2.8f, 2.85f, -29.2f), new Vector3(0.0f, 1.35f, 1.0f));
                    else
                        camCtrl.SetBookmarkView(new Vector3(-2.2f, 2.1f, -8.5f), new Vector3(0f, 1.25f, 1.2f));
                }
            }
            else if (Input.GetKeyDown(KeyCode.X))
            {
                freeKickCurveStyle = (FreeKickCurveStyle)(((int)freeKickCurveStyle + 1) % 4);
            }
            else if (Input.GetKeyDown(KeyCode.Tab) && netSim != null)
            {
                GoalNetStylePreset next = netSim.activePreset == GoalNetStylePreset.MatchTight
                    ? GoalNetStylePreset.FC26Plush
                    : (netSim.activePreset == GoalNetStylePreset.FC26Plush
                        ? GoalNetStylePreset.StreetLoose
                        : GoalNetStylePreset.MatchTight);
                netSim.SetPreset(next, true);
                _peakPocketThisShot = 0f;
            }
            else if (Input.GetKeyDown(KeyCode.M) && netVisual != null) netVisual.ToggleNetVisual();
            else if (Input.GetKeyDown(KeyCode.B) && ballVisual != null) ballVisual.ToggleBallVisual();
            else if (Input.GetKeyDown(KeyCode.L) && ballTrail != null) ballTrail.ToggleTrajectory();
            else if (Input.GetKeyDown(KeyCode.P) && ballTrail != null) ballTrail.ToggleFullMotionPath();
            else if (Input.GetKeyDown(KeyCode.H)) showOnScreenHud = !showOnScreenHud;
            else if (Input.GetKeyDown(KeyCode.T))
            {
                _slowMotionActive = !_slowMotionActive;
                Time.timeScale = _slowMotionActive ? 0.22f : 1.0f;
            }
            else if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.Minus))
            {
                clickShotSpeedKmh = Mathf.Clamp(clickShotSpeedKmh - 15f, 35f, 165f);
            }
            else if (Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.Equals))
            {
                clickShotSpeedKmh = Mathf.Clamp(clickShotSpeedKmh + 15f, 35f, 165f);
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                float restZ = freeKickClickMode ? -Mathf.Clamp(freeKickDistanceM, 16f, 32f) : -6.5f;
                if (netSim != null && netSim.preSettleOnAwake) netSim.PreSettleNetToEquilibrium(240);
                LaunchShot(GoalToWorld(new Vector3(0f, 0.11f, restZ)), Vector3.zero, Vector3.zero, "Reset", false, 1f);
                if (ballTrail != null) ballTrail.ClearAllTrails();
            }
            else if (Input.GetMouseButtonDown(0))
            {
                if (viewCamera == null) viewCamera = Camera.main;
                if (viewCamera == null || ballRb == null) return;

                Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);
                Vector3 localTarget = ResolveGoalLocalTargetFromRay(ray);
                Vector3 worldTarget = GoalToWorld(localTarget);

                if (freeKickClickMode)
                {
                    FireInteractiveCurvedFreeKick(localTarget, worldTarget);
                }
                else
                {
                    Vector3 start = GoalToWorld(new Vector3(0f, 0.25f, -7.5f));
                    float speedMs = Mathf.Max(8f, clickShotSpeedKmh / 3.6f);
                    Vector3 toTarget = worldTarget - start;
                    float dist = toTarget.magnitude;
                    Vector3 dir = dist > 1e-3f ? (toTarget / dist) : GoalDirToWorld(Vector3.forward);
                    float flightT = dist / speedMs;
                    Vector3 vel = dir * speedMs + Vector3.up * (0.5f * 9.81f * flightT);

                    float sideCurveSpin = -Mathf.Clamp(localTarget.x / Mathf.Max(1f, HalfGoalW), -1f, 1f) * clickSpinStrengthRadSec * 0.85f;
                    if (Mathf.Abs(sideCurveSpin) < 12f) sideCurveSpin = 18f;
                    float topSpin = clickSpinStrengthRadSec * 0.72f;
                    Vector3 angVel = GoalDirToWorld(new Vector3(topSpin, sideCurveSpin, -sideCurveSpin * 0.25f));

                    LaunchShot(start, vel, angVel, $"Click Shot ({clickShotSpeedKmh:F0} km/h)", resetNetOnEachShot, 1f);
                }
            }
        }

        private void FireInteractiveCurvedFreeKick(Vector3 localTarget, Vector3 worldTarget)
        {
            float distZ = Mathf.Clamp(freeKickDistanceM, 16f, 32f);
            float fkSpeedKmh = Mathf.Clamp(clickShotSpeedKmh, 82f, 145f);
            float speedMs = fkSpeedKmh / 3.6f;
            float spinMag = Mathf.Clamp(freeKickSpinRadSec, 30f, 98f);

            float startX, sideSpin, topSpin;
            switch (freeKickCurveStyle)
            {
                case FreeKickCurveStyle.LeftCurl:
                    sideSpin = -spinMag;
                    topSpin = spinMag * 0.42f;
                    startX = Mathf.Clamp(localTarget.x - 3.2f, -2.6f, 1.4f);
                    break;
                case FreeKickCurveStyle.RightCurl:
                    sideSpin = spinMag;
                    topSpin = spinMag * 0.42f;
                    startX = Mathf.Clamp(localTarget.x + 3.2f, -1.4f, 2.6f);
                    break;
                case FreeKickCurveStyle.KnuckleDip:
                    sideSpin = Mathf.Clamp(-localTarget.x * 3.5f, -10f, 10f);
                    topSpin = spinMag * 0.96f;
                    startX = Mathf.Clamp(localTarget.x * 0.35f, -1.6f, 1.6f);
                    break;
                default:
                    if (localTarget.x >= 0f) { sideSpin = -spinMag; startX = -1.85f; }
                    else { sideSpin = spinMag; startX = 1.85f; }
                    topSpin = spinMag * 0.42f;
                    break;
            }

            Vector3 start = GoalToWorld(new Vector3(startX, 0.22f, -distZ));
            Vector3 angVel = GoalDirToWorld(new Vector3(topSpin, sideSpin, -sideSpin * 0.24f));
            Vector3 vel = SolveCurvedShotVelocity(start, worldTarget, speedMs, angVel, freeKickMagnusBoost);

            LaunchShot(start, vel, angVel, $"FreeKick {distZ:F0}m [{freeKickCurveStyle}] ({fkSpeedKmh:F0} km/h)", resetNetOnEachShot, freeKickMagnusBoost);
        }

        private Vector3 SolveCurvedShotVelocity(Vector3 startPos, Vector3 targetPos, float launchSpeedMs, Vector3 launchAngVel, float magnusScale)
        {
            float dt = Mathf.Clamp(Time.fixedDeltaTime, 0.005f, 0.033f);
            float mass = (ballRb != null && ballRb.mass > 0.1f) ? ballRb.mass : 0.45f;
            float linDrag = (ballRb != null && ballRb.drag > 0.001f) ? ballRb.drag : 0.18f;
            float angDrag = (ballRb != null && ballRb.angularDrag > 0.001f) ? ballRb.angularDrag : 0.22f;
            float magCoeff = (netSim == null || netSim.enableMagnusEffect)
                ? ((netSim != null ? netSim.magnusLiftCoeff : 0.00085f) * magnusScale)
                : 0f;
            float ballR = netSim != null ? netSim.ballRadius : 0.11f;
            float groundY = GoalTx.position.y;
            Vector3 grav = Physics.gravity;
            Vector3 goalFwd = GoalDirToWorld(Vector3.forward);

            Vector3 toTarget = targetPos - startPos;
            float estT = Mathf.Max(0.2f, toTarget.magnitude / Mathf.Max(10f, launchSpeedMs * 0.90f));
            Vector3 launchDir = (toTarget - 0.5f * grav * (estT * estT)).normalized;
            float targetDepth = Vector3.Dot(targetPos - startPos, goalFwd);

            for (int iter = 0; iter < 8; iter++)
            {
                Vector3 simPos = startPos;
                Vector3 simVel = launchDir * launchSpeedMs;
                Vector3 simAng = launchAngVel;
                float elapsed = 0f;
                Vector3 hitPos = simPos;

                for (int step = 0; step < 260; step++)
                {
                    Vector3 prevPos = simPos;
                    if (magCoeff > 0f && simPos.y > groundY + ballR + 0.03f && simVel.sqrMagnitude > 4.0f && simAng.sqrMagnitude > 1.0f)
                    {
                        Vector3 magForce = magCoeff * Vector3.Cross(simAng, simVel);
                        simVel += (magForce / mass) * dt;
                    }

                    simVel += grav * dt;
                    simVel *= Mathf.Max(0f, 1f - linDrag * dt);
                    simAng *= Mathf.Max(0f, 1f - angDrag * dt);
                    simPos += simVel * dt;
                    elapsed += dt;

                    if (simPos.y < groundY + ballR)
                    {
                        simPos.y = groundY + ballR;
                        if (simVel.y < 0f) simVel.y = -simVel.y * 0.28f;
                    }

                    float prevD = Vector3.Dot(prevPos - startPos, goalFwd);
                    float curD = Vector3.Dot(simPos - startPos, goalFwd);
                    if (curD >= targetDepth && curD > prevD)
                    {
                        float frac = Mathf.Clamp01((targetDepth - prevD) / (curD - prevD));
                        hitPos = Vector3.Lerp(prevPos, simPos, frac);
                        elapsed -= (1f - frac) * dt;
                        break;
                    }
                    hitPos = simPos;
                }

                Vector3 miss = targetPos - hitPos;
                if (miss.sqrMagnitude < 0.0002f) break;

                Vector3 correctedVel = launchDir * launchSpeedMs + (miss / Mathf.Max(0.20f, elapsed)) * 0.88f;
                if (Vector3.Dot(correctedVel, goalFwd) < 5.0f)
                {
                    correctedVel += goalFwd * 5.0f;
                }
                launchDir = correctedVel.normalized;
            }

            return launchDir * launchSpeedMs;
        }

        private Vector3 ResolveGoalLocalTargetFromRay(Ray worldRay)
        {
            float maxX = Mathf.Max(0.5f, HalfGoalW - 0.14f);
            float maxY = Mathf.Max(0.5f, GoalH - 0.12f);

            Vector3 localOrigin = GoalTx.InverseTransformPoint(worldRay.origin);
            Vector3 localDir = GoalTx.InverseTransformDirection(worldRay.direction).normalized;
            Ray localRay = new Ray(localOrigin, localDir);

            if (localOrigin.z < -0.2f)
            {
                Plane mouthPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, 0.25f));
                if (mouthPlane.Raycast(localRay, out float enterFront) && enterFront > 0.05f && enterFront < 120f)
                {
                    Vector3 p = localRay.GetPoint(enterFront);
                    return new Vector3(Mathf.Clamp(p.x, -maxX, maxX), Mathf.Clamp(p.y, 0.18f, maxY), 0.25f);
                }
            }

            Plane backPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, 1.85f));
            if (Mathf.Abs(localDir.z) > 0.18f && backPlane.Raycast(localRay, out float enterBack) && enterBack > 0.05f && enterBack < 60f)
            {
                Vector3 p = localRay.GetPoint(enterBack);
                return new Vector3(Mathf.Clamp(p.x, -maxX, maxX), Mathf.Clamp(p.y, 0.18f, maxY), 1.65f);
            }

            Vector3 goalCenter = new Vector3(0f, GoalH * 0.5f, 1.2f);
            float tClosest = Mathf.Max(0.2f, Vector3.Dot(goalCenter - localOrigin, localDir));
            Vector3 closest = localRay.GetPoint(tClosest);
            return new Vector3(Mathf.Clamp(closest.x, -maxX, maxX), Mathf.Clamp(closest.y, 0.18f, maxY), Mathf.Clamp(closest.z, 0.25f, 1.85f));
        }

        private void FirePresetShot(int index)
        {
            float wScale = HalfGoalW / 3.66f;
            float hScale = GoalH / 2.44f;

            switch (index)
            {
                case 0:
                    LaunchShot(GoalToWorld(new Vector3(0f, 0.45f, -5.5f)), GoalDirToWorld(new Vector3(0f, 5.1f * hScale, 9.86f)), GoalDirToWorld(new Vector3(-28f, 10f, 0f)), "1: SlowChip 40 km/h (Backspin)", resetNetOnEachShot, 1f);
                    break;
                case 1:
                    LaunchShot(GoalToWorld(new Vector3(0.35f * wScale, 0.35f, -7.0f)), GoalDirToWorld(new Vector3(-1.8f * wScale, 4.9f * hScale, 24.45f)), GoalDirToWorld(new Vector3(24f, 38f, 0f)), "2: MidDrive 90 km/h (Curve)", resetNetOnEachShot, 1f);
                    break;
                case 2:
                    LaunchShot(GoalToWorld(new Vector3(0f, 1.15f * hScale, -5.0f)), GoalDirToWorld(new Vector3(0.6f * wScale, 1.7f * hScale, 41.63f)), GoalDirToWorld(new Vector3(36f, -18f, 8f)), "3: PowerBlast 150 km/h", resetNetOnEachShot, 1f);
                    break;
                case 3:
                    LaunchShot(GoalToWorld(new Vector3(0.25f * wScale, 0.112f, -5.6f)), GoalDirToWorld(new Vector3(0f, 0.05f, 38.4f)), GoalDirToWorld(new Vector3(146f, -8f, 0f)), "4: Ground-Roller High Net Climb (138 km/h)", resetNetOnEachShot, 0f);
                    break;
                case 4:
                    LaunchShot(GoalToWorld(new Vector3(-1.80f * wScale, 1.10f * hScale, -6.50f)), GoalDirToWorld(new Vector3(-8.06f * wScale, 1.53f * hScale, 29.43f)), GoalDirToWorld(new Vector3(18f, -14f, 0f)), "5: Post-In Ricochet 110 km/h", resetNetOnEachShot, 1f);
                    break;
                case 5:
                {
                    Vector3 s = GoalToWorld(new Vector3(-2.10f * wScale, 0.22f, -23.8f));
                    Vector3 t = GoalToWorld(new Vector3(2.82f * wScale, 1.98f * hScale, 0.25f));
                    Vector3 a = GoalDirToWorld(new Vector3(34f, -84f, 18f));
                    LaunchShot(s, SolveCurvedShotVelocity(s, t, 114f / 3.6f, a, freeKickMagnusBoost), a, "6: FreeKick 24m Beckham Left-Curl (114 km/h)", resetNetOnEachShot, freeKickMagnusBoost);
                    break;
                }
                case 6:
                {
                    Vector3 s = GoalToWorld(new Vector3(0.65f * wScale, 0.22f, -25.5f));
                    Vector3 t = GoalToWorld(new Vector3(2.92f * wScale, 1.32f * hScale, 0.25f));
                    Vector3 a = GoalDirToWorld(new Vector3(24f, -88f, 22f));
                    float boost = freeKickMagnusBoost * 1.08f;
                    LaunchShot(s, SolveCurvedShotVelocity(s, t, 126f / 3.6f, a, boost), a, "7: FreeKick 25.5m Carlos Trivela (126 km/h)", resetNetOnEachShot, boost);
                    break;
                }
                case 7:
                {
                    Vector3 s = GoalToWorld(new Vector3(2.10f * wScale, 0.22f, -23.8f));
                    Vector3 t = GoalToWorld(new Vector3(-2.82f * wScale, 1.98f * hScale, 0.25f));
                    Vector3 a = GoalDirToWorld(new Vector3(34f, 84f, -18f));
                    LaunchShot(s, SolveCurvedShotVelocity(s, t, 114f / 3.6f, a, freeKickMagnusBoost), a, "8: FreeKick 24m Right-Curl Top-Left (114 km/h)", resetNetOnEachShot, freeKickMagnusBoost);
                    break;
                }
            }
        }

        public void LaunchShot(Vector3 pos, Vector3 vel, Vector3 angVel, string label, bool resetNet, float magnusScale)
        {
            if (Physics.simulationMode == SimulationMode.Script)
            {
                Physics.simulationMode = SimulationMode.FixedUpdate;
            }
            if (netSim != null)
            {
                if (resetNet) netSim.PreSettleNetToEquilibrium(200);
                netSim.NotifyBallTeleported(pos, magnusScale);
            }
            if (ballRb != null)
            {
                ballRb.maxAngularVelocity = 150f;
                ballRb.transform.SetPositionAndRotation(pos, Quaternion.identity);
                ballRb.position = pos;
                ballRb.rotation = Quaternion.identity;
                ballRb.velocity = vel;
                ballRb.angularVelocity = angVel;
                Physics.SyncTransforms();
            }
            if (ballTrail != null && vel.sqrMagnitude > 1e-4f)
            {
                ballTrail.BeginNewShotTrail(pos);
            }
            _peakPocketThisShot = 0f;
            _lastShotLabel = label;
        }

        private void OnGUI()
        {
            if (!showOnScreenHud) return;

            GUILayout.BeginArea(_hudRect, GUI.skin.box);
            string slowTag = _slowMotionActive ? " <color=#FFD54F>[SLOW-MO 0.22x]</color>" : "";
            string trailTag = (ballTrail == null || ballTrail.showTrajectory) ? "<color=#4DD0E1>ON</color>" : "OFF";
            string pathTag = (ballTrail == null || ballTrail.showFullMotionPath) ? "<color=#81C784>ON</color>" : "OFF";
            string fkTag = freeKickClickMode ? $"<color=#FFB74D>ON 24m ({freeKickCurveStyle})</color>" : "OFF (8m Spot)";

            GUILayout.Label($"<b>GoalNet Physics Pro (XPBD + Burst)</b> | {_lastShotLabel}{slowTag}");
            if (netSim != null)
            {
                float speedKmh = ballRb != null ? ballRb.velocity.magnitude * 3.6f : 0f;
                float spinRpm = ballRb != null ? ballRb.angularVelocity.magnitude * 9.5493f : 0f;
                GUILayout.Label($"Preset [Tab]: <b>{netSim.activePreset}</b> | Step: {netSim.LastStepTimeMs:F3} ms ({netSim.SimVertexCount} pts / {netSim.ConstraintCount} cons)");
                GUILayout.Label($"Ball: {speedKmh:F1} km/h | Spin: {spinRpm:F0} RPM | Peak Pocket: {_peakPocketThisShot:F3} m");
            }
            GUILayout.Label($"Shots: [1-5] Close (4=GroundClimb) | [6-8] 24m FreeKicks | [LMB] Shoot ({clickShotSpeedKmh:F0} km/h, [-/=]) | [R] Reset");
            GUILayout.Label($"FreeKick LMB: [K] Mode ({fkTag}) | [X] Curve Style | [G] 24m Cam | [H] Hide HUD");
            GUILayout.Label($"Visual/Time: [Tab] Net | [P] Full Path ({pathTag}) | [L] Trail ({trailTag}) | [B] Ball | [M] Mesh | [T] SlowMo");
            GUILayout.Label("Camera: [RMB+WASD/QE] Fly (Shift Fast / Ctrl Micro) | [MMB] Pan | [Scroll] Zoom | [C/G/F/V] Views");
            GUILayout.EndArea();
        }
    }
}
