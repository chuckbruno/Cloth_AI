using UnityEngine;

namespace FC26PitchTurfPro
{
    /// <summary>
    /// Interactive camera bookmark & live quality/FPS overlay for inspecting the FC26 Stadium Pitch
    /// from Macro Blade Close-Up, Penalty Kick, Corner Chalk Line, and TV Broadcast angles.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FC26StadiumCameraShowcase : MonoBehaviour
    {
        public FC26PitchController pitchController;
        public Transform soccerBallTransform;
        public bool showHudOverlay = true;

        [Header("Fly Camera Controls")]
        public float moveSpeed = 8.0f;
        public float fastMultiplier = 3.2f;
        public float slowMultiplier = 0.18f;
        public float lookSensitivity = 2.3f;
        public float minHeightAboveGround = 0.06f;

        private float _yaw;
        private float _pitch;
        private float _smoothedDeltaTime = 0.016f;
        private string _activeViewLabel = "Penalty Kick View";

        private void Start()
        {
            var cam = GetComponent<Camera>();
            if (cam != null && cam.nearClipPlane > 0.03f)
            {
                cam.nearClipPlane = 0.03f;
            }

            if (pitchController == null)
            {
                pitchController = FindObjectOfType<FC26PitchController>();
            }
            FC26PitchController.ConfigureOptimalUrpStadiumShadows(95f, 4);
            SyncEuler();
        }

        public void SetCameraView(Vector3 pos, Vector3 lookAt, string label)
        {
            transform.position = pos;
            transform.LookAt(lookAt);
            _activeViewLabel = label;
            SyncEuler();
        }

        private void SyncEuler()
        {
            Vector3 e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f && dt < 0.5f)
            {
                _smoothedDeltaTime = Mathf.Lerp(_smoothedDeltaTime, dt, 0.08f);
            }

            float halfL = pitchController != null ? pitchController.pitchLength * 0.5f : 52.5f;
            float halfW = pitchController != null ? pitchController.pitchWidth * 0.5f : 34.0f;

            // Camera Angle Bookmarks (Keys 5 / 6 / 7 / 8 - avoids clashing with SoccerShotController 1-4 if present!)
            if (Input.GetKeyDown(KeyCode.Alpha5))
            {
                Vector3 ballPos = soccerBallTransform != null ? soccerBallTransform.position : new Vector3(0f, 0.11f, halfL - 11f);
                SetCameraView(ballPos + new Vector3(-0.42f, 0.20f, -0.58f), ballPos + new Vector3(0f, 0.04f, 0.25f), "Macro 3D Grass & Ball Shadow");
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha6))
            {
                SetCameraView(new Vector3(-1.8f, 1.65f, halfL - 15.8f), new Vector3(0f, 1.05f, halfL + 0.5f), "FC26 Penalty / Free-Kick View");
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha7))
            {
                SetCameraView(new Vector3(0f, 19.5f, -36.5f), new Vector3(0f, 0f, 4.0f), "FC26 TV Broadcast Stadium View");
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha8))
            {
                SetCameraView(new Vector3(halfW - 1.6f, 0.42f, halfL - 1.8f), new Vector3(halfW - 0.1f, 0.02f, halfL - 0.1f), "Corner Arc Chalk-Painted Grass");
                return;
            }

            // Live Grass Quality Preset Switcher (F1 - F4)
            if (pitchController != null)
            {
                if (Input.GetKeyDown(KeyCode.F1)) SetQuality(FC26GrassQualityPreset.Low_Mobile120FPS);
                if (Input.GetKeyDown(KeyCode.F2)) SetQuality(FC26GrassQualityPreset.Medium_Balanced60FPS);
                if (Input.GetKeyDown(KeyCode.F3)) SetQuality(FC26GrassQualityPreset.High_FC26Match);
                if (Input.GetKeyDown(KeyCode.F4)) SetQuality(FC26GrassQualityPreset.Ultra_FC26Cinema);
                if (Input.GetKeyDown(KeyCode.M))
                {
                    pitchController.mowingPattern = (FC26MowingPattern)(((int)pitchController.mowingPattern + 1) % 4);
                    pitchController.SyncAllMaterialProperties();
                }
            }

            if (Input.GetKeyDown(KeyCode.H))
            {
                showHudOverlay = !showHudOverlay;
            }

            // Free-fly camera only if RuntimeCameraController is NOT already driving this camera
            if (GetComponent<GoalNetPhysicsPro.RuntimeCameraController>() == null)
            {
                if (Input.GetMouseButton(1))
                {
                    _yaw += Input.GetAxis("Mouse X") * lookSensitivity;
                    _pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * lookSensitivity, -88f, 88f);
                    transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                }

                float speed = moveSpeed;
                if (Input.GetKey(KeyCode.LeftShift)) speed *= fastMultiplier;
                if (Input.GetKey(KeyCode.LeftControl)) speed *= slowMultiplier;

                Vector3 move = Vector3.zero;
                if (Input.GetKey(KeyCode.W)) move += transform.forward;
                if (Input.GetKey(KeyCode.S)) move -= transform.forward;
                if (Input.GetKey(KeyCode.D)) move += transform.right;
                if (Input.GetKey(KeyCode.A)) move -= transform.right;
                if (Input.GetKey(KeyCode.E)) move += Vector3.up;
                if (Input.GetKey(KeyCode.Q)) move -= Vector3.up;

                if (move.sqrMagnitude > 0.001f)
                {
                    Vector3 next = transform.position + move.normalized * (speed * Mathf.Min(dt, 0.05f));
                    next.y = Mathf.Max(minHeightAboveGround, next.y);
                    transform.position = next;
                }
            }
        }

        private void SetQuality(FC26GrassQualityPreset preset)
        {
            pitchController.qualityPreset = preset;
            pitchController.SyncAllMaterialProperties();
        }

        private void OnGUI()
        {
            if (!showHudOverlay || pitchController == null) return;

            float fps = 1f / Mathf.Max(0.0005f, _smoothedDeltaTime);
            float ms = _smoothedDeltaTime * 1000f;

            GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                padding = new RectOffset(10, 10, 8, 8)
            };
            GUI.backgroundColor = new Color(0.05f, 0.09f, 0.07f, 0.82f);

            string modeInfo = pitchController.customGrassBladeMesh != null
                ? "Custom Mesh"
                : $"{pitchController.bladesPerMicroPatch}-Blade Micro-Sod (~{pitchController.HeroBladesPerSquareMeter:F0} blades/m²)";
            string info =
                $"<b>FC26 Pitch Turf Pro</b>  |  <b>{fps:F0} FPS</b> ({ms:F1} ms)\n" +
                $"Pitch: FIFA {pitchController.pitchLength:F0}m x {pitchController.pitchWidth:F0}m  |  Stripe: {pitchController.mowingPattern}\n" +
                $"Grass Tier: <b>{pitchController.qualityPreset}</b> ({modeInfo})\n" +
                $"Cam [5] Macro Grass  [6] Penalty  [7] Broadcast  [8] Corner  |  [F1-F4] Quality  [M] Stripe  [H] Hide";

            Rect rect = new Rect(14f, Screen.height - 96f, 610f, 82f);
            GUI.Box(rect, GUIContent.none, boxStyle);

            GUIStyle richLabel = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = 12
            };
            richLabel.normal.textColor = new Color(0.92f, 0.97f, 0.93f, 1f);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, rect.height - 12f), info, richLabel);
        }
    }
}
