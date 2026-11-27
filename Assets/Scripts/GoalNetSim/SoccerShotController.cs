using UnityEngine;

namespace GoalNetSim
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
        public GoalNetSimulation netSim;
        public GoalNetVisualController netVisual;
        public SoccerBallVisualController ballVisual;
        public SoccerBallTrailController ballTrail;
        public Rigidbody ballRb;
        public Camera viewCamera;

        [Header("Interactive Click-Shot Settings")]
        public float clickShotSpeedKmh = 112f;
        public float clickSpinStrengthRadSec = 46f;
        [Tooltip("If false (default), shooting keeps the net's current live deformation and momentum; press R to force-reset the net.")]
        public bool resetNetOnEachShot = false;

        [Header("Long-Range Banana Free-Kick Settings [K / 6-8]")]
        public bool freeKickClickMode = false;
        public FreeKickCurveStyle freeKickCurveStyle = FreeKickCurveStyle.AutoBanana;
        public float freeKickDistanceM = 23.8f;
        public float freeKickSpinRadSec = 84f;
        public float freeKickMagnusBoost = 1.95f;

        private string _lastShotLabel = "Ready (Press 1-8 or Left-Click Goal)";
        private float _peakPocketThisShot;
        private bool _slowMotionActive;
        private readonly Rect _hudRect = new Rect(14, 14, 610, 238);

        private void Start()
        {
            if (netSim == null) netSim = FindObjectOfType<GoalNetSimulation>();
            if (netVisual == null) netVisual = FindObjectOfType<GoalNetVisualController>();
            if (ballRb == null)
            {
                var b = GameObject.Find("SoccerBall");
                if (b != null) ballRb = b.GetComponent<Rigidbody>();
            }
            if (ballVisual == null && ballRb != null)
            {
                ballVisual = ballRb.GetComponent<SoccerBallVisualController>();
                if (ballVisual == null) ballVisual = ballRb.gameObject.AddComponent<SoccerBallVisualController>();
            }
            if (ballVisual != null) ballVisual.ApplyMaterial();

            if (ballTrail == null && ballRb != null)
            {
                ballTrail = ballRb.GetComponent<SoccerBallTrailController>();
                if (ballTrail == null) ballTrail = ballRb.gameObject.AddComponent<SoccerBallTrailController>();
            }
            if (ballTrail != null)
            {
                ballTrail.SetNetSimReference(netSim);
                ballTrail.EnsureMaterialsReady();
            }

            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null && viewCamera.GetComponent<RuntimeCameraController>() == null)
            {
                viewCamera.gameObject.AddComponent<RuntimeCameraController>();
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
                    float camZ = viewCamera.transform.position.z;
                    if (freeKickClickMode && camZ > -16.0f && camZ < -3.0f)
                    {
                        camCtrl.SetBookmarkView(new Vector3(-2.8f, 2.85f, -29.2f), new Vector3(0.0f, 1.35f, 1.0f));
                    }
                    else if (!freeKickClickMode && camZ < -18.0f)
                    {
                        camCtrl.SetBookmarkView(new Vector3(-2.2f, 2.1f, -8.5f), new Vector3(0f, 1.25f, 1.2f));
                    }
                }
            }
            else if (Input.GetKeyDown(KeyCode.X))
            {
                freeKickCurveStyle = (FreeKickCurveStyle)(((int)freeKickCurveStyle + 1) % 4);
            }
            else if (Input.GetKeyDown(KeyCode.Tab) && netSim != null)
            {
                // Cycle all 3 presets: MatchTight (Taut Rebound) -> FC26Plush (Soft Big Bulge) -> StreetLoose
                GoalNetStylePreset next = netSim.activePreset == GoalNetStylePreset.MatchTight
                    ? GoalNetStylePreset.FC26Plush
                    : (netSim.activePreset == GoalNetStylePreset.FC26Plush
                        ? GoalNetStylePreset.StreetLoose
                        : GoalNetStylePreset.MatchTight);
                netSim.SetPreset(next, true);
                _peakPocketThisShot = 0f;
            }
            else if (Input.GetKeyDown(KeyCode.M) && netVisual != null)
            {
                netVisual.ToggleNetVisual();
            }
            else if (Input.GetKeyDown(KeyCode.B) && ballVisual != null)
            {
                ballVisual.ToggleBallVisual();
            }
            else if (Input.GetKeyDown(KeyCode.L))
            {
                if (ballTrail == null && ballRb != null)
                {
                    ballTrail = ballRb.GetComponent<SoccerBallTrailController>() ?? ballRb.gameObject.AddComponent<SoccerBallTrailController>();
                }
                if (ballTrail != null)
                {
                    ballTrail.ToggleTrajectory();
                }
            }
            else if (Input.GetKeyDown(KeyCode.P))
            {
                if (ballTrail == null && ballRb != null)
                {
                    ballTrail = ballRb.GetComponent<SoccerBallTrailController>() ?? ballRb.gameObject.AddComponent<SoccerBallTrailController>();
                }
                if (ballTrail != null)
                {
                    ballTrail.ToggleFullMotionPath();
                }
            }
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
                LaunchShot(new Vector3(0f, 0.11f, restZ), Vector3.zero, Vector3.zero, "Reset", true, 1f);
            }
            else if (Input.GetMouseButtonDown(0))
            {
                if (viewCamera == null) viewCamera = Camera.main;
                if (ballRb == null)
                {
                    var b = GameObject.Find("SoccerBall");
                    if (b != null) ballRb = b.GetComponent<Rigidbody>();
                }
                if (viewCamera == null || ballRb == null) return;

                Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);
                Vector3 target = ResolveGoalTargetFromRay(ray, viewCamera.transform.position);

                if (freeKickClickMode)
                {
                    FireInteractiveCurvedFreeKick(target);
                }
                else
                {
                    // Original close-range penalty-spot click shot (100% untouched)
                    Vector3 start = new Vector3(0f, 0.25f, -7.5f);
                    float speedMs = Mathf.Max(8f, clickShotSpeedKmh / 3.6f);
                    Vector3 toTarget = target - start;
                    float dist = toTarget.magnitude;
                    Vector3 dir = dist > 1e-3f ? (toTarget / dist) : Vector3.forward;
                    float flightT = dist / speedMs;
                    Vector3 vel = dir * speedMs + Vector3.up * (0.5f * 9.81f * flightT);

                    // Strong visible topspin + natural inward-curling banana sidespin based on horizontal aim
                    float sideCurveSpin = -Mathf.Clamp(target.x / 3.5f, -1f, 1f) * clickSpinStrengthRadSec * 0.85f;
                    if (Mathf.Abs(sideCurveSpin) < 12f) sideCurveSpin = 18f;
                    float topSpin = clickSpinStrengthRadSec * 0.72f;
                    Vector3 angVel = new Vector3(topSpin, sideCurveSpin, -sideCurveSpin * 0.25f);

                    LaunchShot(start, vel, angVel, $"Click Shot ({clickShotSpeedKmh:F0} km/h)", resetNetOnEachShot, 1f);
                }
            }
        }

        private void FireInteractiveCurvedFreeKick(Vector3 target)
        {
            float distZ = Mathf.Clamp(freeKickDistanceM, 16f, 32f);
            float fkSpeedKmh = Mathf.Clamp(clickShotSpeedKmh, 82f, 145f);
            float speedMs = fkSpeedKmh / 3.6f;
            float spinMag = Mathf.Clamp(freeKickSpinRadSec, 30f, 98f);

            float startX;
            float sideSpin;
            float topSpin;

            switch (freeKickCurveStyle)
            {
                case FreeKickCurveStyle.LeftCurl:
                    sideSpin = -spinMag;
                    topSpin = spinMag * 0.42f;
                    startX = Mathf.Clamp(target.x - 3.2f, -2.6f, 1.4f);
                    break;
                case FreeKickCurveStyle.RightCurl:
                    sideSpin = spinMag;
                    topSpin = spinMag * 0.42f;
                    startX = Mathf.Clamp(target.x + 3.2f, -1.4f, 2.6f);
                    break;
                case FreeKickCurveStyle.KnuckleDip:
                    sideSpin = Mathf.Clamp(-target.x * 3.5f, -10f, 10f);
                    topSpin = spinMag * 0.96f;
                    startX = Mathf.Clamp(target.x * 0.35f, -1.6f, 1.6f);
                    break;
                default: // AutoBanana: curve around outside of wall inward into target side
                    if (target.x >= 0f)
                    {
                        sideSpin = -spinMag;
                        startX = -1.85f;
                    }
                    else
                    {
                        sideSpin = spinMag;
                        startX = 1.85f;
                    }
                    topSpin = spinMag * 0.42f;
                    break;
            }

            Vector3 start = new Vector3(startX, 0.22f, -distZ);
            Vector3 angVel = new Vector3(topSpin, sideSpin, -sideSpin * 0.24f);
            Vector3 vel = SolveCurvedShotVelocity(start, target, speedMs, angVel, freeKickMagnusBoost);

            LaunchShot(
                start,
                vel,
                angVel,
                $"FreeKick {distZ:F0}m [{GetCurveStyleShortName()}] ({fkSpeedKmh:F0} km/h)",
                resetNetOnEachShot,
                freeKickMagnusBoost);
        }

        private Vector3 SolveCurvedShotVelocity(
            Vector3 startPos,
            Vector3 targetPos,
            float launchSpeedMs,
            Vector3 launchAngVel,
            float magnusScale)
        {
            float dt = Mathf.Clamp(Time.fixedDeltaTime, 0.005f, 0.033f);
            float mass = (ballRb != null && ballRb.mass > 0.1f) ? ballRb.mass : 0.45f;
            float linDrag = (ballRb != null && ballRb.drag > 0.001f) ? ballRb.drag : 0.18f;
            float angDrag = (ballRb != null && ballRb.angularDrag > 0.001f) ? ballRb.angularDrag : 0.22f;
            float magCoeff = (netSim == null || netSim.enableMagnusEffect)
                ? ((netSim != null ? netSim.magnusLiftCoeff : 0.00085f) * magnusScale)
                : 0f;
            float ballR = netSim != null ? netSim.ballRadius : 0.11f;
            Vector3 grav = Physics.gravity;

            Vector3 toTarget = targetPos - startPos;
            float dist = Mathf.Max(1f, toTarget.magnitude);
            float estT = dist / Mathf.Max(10f, launchSpeedMs * 0.90f);
            Vector3 launchDir = (toTarget - 0.5f * grav * (estT * estT)).normalized;

            for (int iter = 0; iter < 8; iter++)
            {
                Vector3 simPos = startPos;
                Vector3 simVel = launchDir * launchSpeedMs;
                Vector3 simAng = launchAngVel;
                float elapsed = 0f;
                bool reached = false;
                Vector3 hitPos = simPos;

                for (int step = 0; step < 260; step++)
                {
                    Vector3 prevPos = simPos;

                    // 1. Airborne Magnus force (matches GoalNetSimulation.StepSimulation)
                    if (magCoeff > 0f && simPos.y > ballR + 0.03f && simVel.sqrMagnitude > 4.0f && simAng.sqrMagnitude > 1.0f)
                    {
                        Vector3 magForce = magCoeff * Vector3.Cross(simAng, simVel);
                        simVel += (magForce / mass) * dt;
                    }

                    // 2. PhysX gravity + linear/angular damping + integration
                    simVel += grav * dt;
                    simVel *= Mathf.Max(0f, 1f - linDrag * dt);
                    simAng *= Mathf.Max(0f, 1f - angDrag * dt);
                    simPos += simVel * dt;
                    elapsed += dt;

                    if (simPos.y < ballR)
                    {
                        simPos.y = ballR;
                        if (simVel.y < 0f) simVel.y = -simVel.y * 0.28f;
                    }

                    if (simPos.z >= targetPos.z && simPos.z > prevPos.z)
                    {
                        float frac = Mathf.Clamp01((targetPos.z - prevPos.z) / (simPos.z - prevPos.z));
                        hitPos = Vector3.Lerp(prevPos, simPos, frac);
                        elapsed -= (1f - frac) * dt;
                        reached = true;
                        break;
                    }
                }

                if (!reached)
                {
                    hitPos = simPos;
                }

                Vector3 miss = targetPos - hitPos;
                if (miss.sqrMagnitude < 0.0002f) break;

                Vector3 correctedVel = launchDir * launchSpeedMs + (miss / Mathf.Max(0.20f, elapsed)) * 0.88f;
                if (correctedVel.z < 5.0f) correctedVel.z = 5.0f;
                launchDir = correctedVel.normalized;
            }

            return launchDir * launchSpeedMs;
        }

        private string GetCurveStyleShortName()
        {
            switch (freeKickCurveStyle)
            {
                case FreeKickCurveStyle.LeftCurl: return "Left-Curl";
                case FreeKickCurveStyle.RightCurl: return "Right-Curl";
                case FreeKickCurveStyle.KnuckleDip: return "Topspin-Dip";
                default: return "Auto-Banana";
            }
        }

        private static Vector3 ResolveGoalTargetFromRay(Ray ray, Vector3 camPos)
        {
            // 1. Standard front or 24m free-kick view: intersect goalmouth plane z = 0.25
            if (camPos.z < -0.2f)
            {
                Plane mouthPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, 0.25f));
                if (mouthPlane.Raycast(ray, out float enterFront) && enterFront > 0.05f && enterFront < 120f)
                {
                    Vector3 p = ray.GetPoint(enterFront);
                    return new Vector3(
                        Mathf.Clamp(p.x, -3.60f, 3.60f),
                        Mathf.Clamp(p.y, 0.20f, 2.42f),
                        0.25f);
                }
            }

            // 2. Close-up, side (V), inside-goal, or rear camera views:
            //    First try back-net plane z = 2.15, otherwise project onto camera-facing plane through goal center
            Plane backNetPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, 2.15f));
            if (Mathf.Abs(ray.direction.z) > 0.18f && backNetPlane.Raycast(ray, out float enterBack) && enterBack > 0.05f && enterBack < 60f)
            {
                Vector3 p = ray.GetPoint(enterBack);
                if (Mathf.Abs(p.x) <= 4.8f && p.y >= -0.8f && p.y <= 3.8f)
                {
                    return new Vector3(
                        Mathf.Clamp(p.x, -3.50f, 3.50f),
                        Mathf.Clamp(p.y, 0.22f, 2.38f),
                        1.85f);
                }
            }

            Vector3 goalCenter = new Vector3(0f, 1.22f, 1.55f);
            float tClosest = Mathf.Max(0.2f, Vector3.Dot(goalCenter - ray.origin, ray.direction));
            Vector3 closest = ray.GetPoint(tClosest);
            return new Vector3(
                Mathf.Clamp(closest.x, -3.50f, 3.50f),
                Mathf.Clamp(closest.y, 0.22f, 2.38f),
                Mathf.Clamp(closest.z, 0.25f, 2.05f));
        }

        private void FirePresetShot(int index)
        {
            switch (index)
            {
                case 0:
                    LaunchShot(new Vector3(0f, 0.45f, -5.5f), new Vector3(0f, 5.1f, 9.86f), new Vector3(-28f, 10f, 0f), "1: SlowChip 40 km/h (Backspin)", resetNetOnEachShot, 1f);
                    break;
                case 1:
                    LaunchShot(new Vector3(0.35f, 0.35f, -7.0f), new Vector3(-1.8f, 4.9f, 24.45f), new Vector3(24f, 38f, 0f), "2: MidDrive 90 km/h (Curve)", resetNetOnEachShot, 1f);
                    break;
                case 2:
                    LaunchShot(new Vector3(0f, 1.15f, -5.0f), new Vector3(0.6f, 1.7f, 41.63f), new Vector3(36f, -18f, 8f), "3: PowerBlast 150 km/h (Topspin)", resetNetOnEachShot, 1f);
                    break;
                case 3:
                    LaunchShot(new Vector3(-1.20f, 0.35f, -7.5f), new Vector3(13.80f, 7.35f, 30.95f), new Vector3(22f, -48f, 10f), "4: TopCorner 125 km/h (Banana)", resetNetOnEachShot, 1f);
                    break;
                case 4:
                    LaunchShot(new Vector3(-1.80f, 1.10f, -6.50f), new Vector3(-8.06f, 1.53f, 29.43f), new Vector3(18f, -14f, 0f), "5: PostIn 110 km/h", resetNetOnEachShot, 1f);
                    break;
                case 5:
                {
                    // 6: 24m Beckham-style Left-Curl around wall into Upper-Right 90
                    Vector3 start = new Vector3(-2.10f, 0.22f, -23.8f);
                    Vector3 target = new Vector3(2.88f, 2.05f, 0.25f);
                    Vector3 angVel = new Vector3(34f, -84f, 18f);
                    Vector3 vel = SolveCurvedShotVelocity(start, target, 114f / 3.6f, angVel, freeKickMagnusBoost);
                    LaunchShot(start, vel, angVel, "6: FreeKick 24m Beckham Left-Curl (114 km/h)", resetNetOnEachShot, freeKickMagnusBoost);
                    break;
                }
                case 6:
                {
                    // 7: 25.5m Roberto Carlos Outside-Foot Violent Banana inside Right Post
                    Vector3 start = new Vector3(0.65f, 0.22f, -25.5f);
                    Vector3 target = new Vector3(3.02f, 1.32f, 0.25f);
                    Vector3 angVel = new Vector3(24f, -88f, 22f);
                    float boost = freeKickMagnusBoost * 1.08f;
                    Vector3 vel = SolveCurvedShotVelocity(start, target, 126f / 3.6f, angVel, boost);
                    LaunchShot(start, vel, angVel, "7: FreeKick 25.5m Carlos Trivela (126 km/h)", resetNetOnEachShot, boost);
                    break;
                }
                case 7:
                {
                    // 8: 24m Right-Curl around wall into Upper-Left 90
                    Vector3 start = new Vector3(2.10f, 0.22f, -23.8f);
                    Vector3 target = new Vector3(-2.88f, 2.05f, 0.25f);
                    Vector3 angVel = new Vector3(34f, 84f, -18f);
                    Vector3 vel = SolveCurvedShotVelocity(start, target, 114f / 3.6f, angVel, freeKickMagnusBoost);
                    LaunchShot(start, vel, angVel, "8: FreeKick 24m Right-Curl Top-Left (114 km/h)", resetNetOnEachShot, freeKickMagnusBoost);
                    break;
                }
            }
        }

        private void LaunchShot(Vector3 pos, Vector3 vel, Vector3 angVel, string label, bool resetNet, float magnusScale)
        {
            if (Physics.simulationMode == SimulationMode.Script)
            {
                Physics.simulationMode = SimulationMode.FixedUpdate;
            }
            if (netSim != null)
            {
                if (resetNet)
                {
                    netSim.ResetNetToRestPose();
                }
                netSim.NotifyBallTeleported(pos, magnusScale);
            }
            if (ballRb != null)
            {
                ballRb.maxAngularVelocity = 110f;
                ballRb.transform.SetPositionAndRotation(pos, Quaternion.identity);
                ballRb.position = pos;
                ballRb.rotation = Quaternion.identity;
                ballRb.velocity = vel;
                ballRb.angularVelocity = angVel;
                Physics.SyncTransforms();
            }
            if (ballTrail != null)
            {
                if (resetNet && vel.sqrMagnitude < 1e-4f) ballTrail.ClearAllTrails();
                else ballTrail.BeginNewShotTrail(pos);
            }
            _peakPocketThisShot = 0f;
            _lastShotLabel = label;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(_hudRect, GUI.skin.box);
            string slowTag = _slowMotionActive ? " <color=#FFD54F>[SLOW-MO 0.22x]</color>" : "";
            string trailTag = (ballTrail == null || ballTrail.showTrajectory) ? "<color=#4DD0E1>ON</color>" : "OFF";
            string pathTag = (ballTrail == null || ballTrail.showFullMotionPath) ? "<color=#81C784>ON</color>" : "OFF";
            string fkTag = freeKickClickMode
                ? $"<color=#FFB74D>ON 24m ({GetCurveStyleShortName()})</color>"
                : "OFF (8m Spot)";

            GUILayout.Label($"<b>XPBD + Burst GoalNet Simulation</b> | {_lastShotLabel}{slowTag}");
            if (netSim != null)
            {
                float speedKmh = ballRb != null ? ballRb.velocity.magnitude * 3.6f : 0f;
                float spinRpm = ballRb != null ? ballRb.angularVelocity.magnitude * 9.5493f : 0f;
                GUILayout.Label($"Preset [Tab]: <b>{netSim.activePreset}</b> | Solver Step: {netSim.LastStepTimeMs:F3} ms");
                GUILayout.Label($"Ball: {speedKmh:F1} km/h | Spin: {spinRpm:F0} RPM | Peak Pocket: {_peakPocketThisShot:F3} m");
            }
            GUILayout.Label($"Shots: [1-5] Close | [6-8] 24m Banana FreeKicks | [LMB] Shoot ({clickShotSpeedKmh:F0} km/h, [-/=]) | [R] Reset");
            GUILayout.Label($"FreeKick LMB: [K] Mode ({fkTag}) | [X] Curve Style | [G] 24m Cam");
            GUILayout.Label($"Visual/Time: [Tab] Net | [P] Full Path ({pathTag}) | [L] Trail ({trailTag}) | [B] Ball | [M] Mesh | [T] SlowMo");
            GUILayout.Label("Camera: [RMB+WASD/QE] Fly (Shift Fast / Ctrl Micro) | [MMB] Pan | [Scroll] Zoom | [C/G/F/V] Views");
            GUILayout.EndArea();
        }
    }
}
