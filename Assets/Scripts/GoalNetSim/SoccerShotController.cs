using UnityEngine;

namespace GoalNetSim
{
    public class SoccerShotController : MonoBehaviour
    {
        public GoalNetSimulation netSim;
        public GoalNetVisualController netVisual;
        public Rigidbody ballRb;
        public Camera viewCamera;

        [Header("Interactive Click-Shot Speed (km/h)")]
        public float clickShotSpeedKmh = 105f;
        [Tooltip("If false (default), shooting keeps the net's current live deformation and momentum; press R to force-reset the net.")]
        public bool resetNetOnEachShot = false;

        private string _lastShotLabel = "Ready (Press 1-5 or Left-Click Goal)";
        private float _peakPocketThisShot;

        private void Start()
        {
            if (netSim == null) netSim = FindObjectOfType<GoalNetSimulation>();
            if (netVisual == null) netVisual = FindObjectOfType<GoalNetVisualController>();
            if (ballRb == null)
            {
                var b = GameObject.Find("SoccerBall");
                if (b != null) ballRb = b.GetComponent<Rigidbody>();
            }
            if (viewCamera == null) viewCamera = Camera.main;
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
            else if (Input.GetKeyDown(KeyCode.Tab) && netSim != null)
            {
                var next = netSim.activePreset == GoalNetStylePreset.MatchTight
                    ? GoalNetStylePreset.StreetLoose
                    : GoalNetStylePreset.MatchTight;
                netSim.SetPreset(next, true);
                _peakPocketThisShot = 0f;
            }
            else if (Input.GetKeyDown(KeyCode.M) && netVisual != null)
            {
                netVisual.ToggleNetVisual();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                LaunchShot(new Vector3(0f, 0.11f, -6.5f), Vector3.zero, Vector3.zero, "Reset", true);
            }
            else if (Input.GetMouseButtonDown(0) && viewCamera != null && ballRb != null)
            {
                Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);
                Plane goalPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, 0.25f));
                if (goalPlane.Raycast(ray, out float enter) && enter > 0.5f)
                {
                    Vector3 target = ray.GetPoint(enter);
                    target.x = Mathf.Clamp(target.x, -4.2f, 4.2f);
                    target.y = Mathf.Clamp(target.y, 0.2f, 2.8f);
                    Vector3 start = new Vector3(0f, 0.25f, -7.5f);
                    float speedMs = clickShotSpeedKmh / 3.6f;
                    Vector3 dir = (target - start).normalized;
                    // Compensate slightly for gravity over flight time
                    float flightT = Vector3.Distance(start, target) / speedMs;
                    Vector3 vel = dir * speedMs + Vector3.up * (0.5f * 9.81f * flightT);
                    LaunchShot(start, vel, new Vector3(0f, 8f, 0f), $"Click Shot ({clickShotSpeedKmh:F0} km/h)", resetNetOnEachShot);
                }
            }
        }

        private void FirePresetShot(int index)
        {
            switch (index)
            {
                case 0:
                    LaunchShot(new Vector3(0f, 0.45f, -5.5f), new Vector3(0f, 5.1f, 9.86f), new Vector3(-12f, 0f, 0f), "1: SlowChip 40 km/h", resetNetOnEachShot);
                    break;
                case 1:
                    LaunchShot(new Vector3(0.35f, 0.35f, -7.0f), new Vector3(-1.8f, 4.9f, 24.45f), new Vector3(0f, 15f, 0f), "2: MidDrive 90 km/h", resetNetOnEachShot);
                    break;
                case 2:
                    LaunchShot(new Vector3(0f, 1.15f, -5.0f), new Vector3(0.6f, 1.7f, 41.63f), new Vector3(8f, 0f, 0f), "3: PowerBlast 150 km/h", resetNetOnEachShot);
                    break;
                case 3:
                    LaunchShot(new Vector3(-1.20f, 0.35f, -7.5f), new Vector3(13.80f, 7.35f, 30.95f), new Vector3(-6f, -14f, 0f), "4: TopCorner 125 km/h", resetNetOnEachShot);
                    break;
                case 4:
                    LaunchShot(new Vector3(-1.80f, 1.10f, -6.50f), new Vector3(-8.06f, 1.53f, 29.43f), new Vector3(0f, -8f, 0f), "5: PostIn 110 km/h", resetNetOnEachShot);
                    break;
            }
        }

        private void LaunchShot(Vector3 pos, Vector3 vel, Vector3 angVel, string label, bool resetNet)
        {
            if (netSim != null)
            {
                if (resetNet)
                {
                    netSim.ResetNetToRestPose();
                }
                netSim.NotifyBallTeleported(pos);
            }
            if (ballRb != null)
            {
                ballRb.transform.SetPositionAndRotation(pos, Quaternion.identity);
                ballRb.position = pos;
                ballRb.rotation = Quaternion.identity;
                ballRb.velocity = vel;
                ballRb.angularVelocity = angVel;
                Physics.SyncTransforms();
            }
            _peakPocketThisShot = 0f;
            _lastShotLabel = label;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(14, 14, 420, 180), GUI.skin.box);
            GUILayout.Label($"<b>XPBD + Burst GoalNet Simulation</b> | Shot: {_lastShotLabel}");
            if (netSim != null)
            {
                float speedKmh = ballRb != null ? ballRb.velocity.magnitude * 3.6f : 0f;
                GUILayout.Label($"Preset [Tab]: {netSim.activePreset} | Solver Step: {netSim.LastStepTimeMs:F3} ms");
                GUILayout.Label($"Ball Speed: {speedKmh:F1} km/h | Peak Pocket: {_peakPocketThisShot:F3} m");
            }
            GUILayout.Label("Keys: [1-5] Benchmark Shots | [Tab] Preset | [M] Net Shader | [R] Reset | [LMB] Shoot");
            GUILayout.EndArea();
        }
    }
}
