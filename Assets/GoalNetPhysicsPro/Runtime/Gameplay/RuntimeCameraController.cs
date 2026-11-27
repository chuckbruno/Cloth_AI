using UnityEngine;

namespace GoalNetPhysicsPro
{
    [RequireComponent(typeof(Camera))]
    public class RuntimeCameraController : MonoBehaviour
    {
        [Header("6-DOF Fly Camera Settings")]
        [Tooltip("Base WASD/QE movement speed in meters/second.")]
        public float moveSpeed = 5.5f;
        [Tooltip("Hold Shift to boost movement speed.")]
        public float fastMultiplier = 2.8f;
        [Tooltip("Hold Ctrl for precision close-up inspection movement.")]
        public float slowMultiplier = 0.22f;
        [Tooltip("Right-Mouse-Button free-look sensitivity.")]
        public float lookSensitivity = 2.4f;
        [Tooltip("Middle-Mouse-Button pan sensitivity.")]
        public float panSpeed = 0.014f;
        [Tooltip("Scroll wheel zoom speed.")]
        public float scrollZoomSpeed = 3.2f;
        [Tooltip("Minimum camera height above y=0 to prevent clipping below turf.")]
        public float minGroundHeight = 0.08f;

        [Header("Optional Target Goal Reference (for C/G/F/V Bookmarks)")]
        public Transform targetGoalTransform;

        private Camera _cam;
        private float _yaw;
        private float _pitch;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null && _cam.nearClipPlane > 0.04f)
            {
                _cam.nearClipPlane = 0.04f;
            }
            SyncAnglesFromTransform();
        }

        private void OnEnable()
        {
            SyncAnglesFromTransform();
        }

        public void SyncAnglesFromTransform()
        {
            Vector3 euler = transform.eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }

        public void SetBookmarkView(Vector3 localOffsetFromGoal, Vector3 localLookTargetFromGoal, bool relativeToGoal = true)
        {
            if (relativeToGoal && targetGoalTransform != null)
            {
                transform.position = targetGoalTransform.TransformPoint(localOffsetFromGoal);
                transform.LookAt(targetGoalTransform.TransformPoint(localLookTargetFromGoal));
            }
            else
            {
                transform.position = localOffsetFromGoal;
                transform.LookAt(localLookTargetFromGoal);
            }
            SyncAnglesFromTransform();
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.2f) dt = 0.016f;

            if (targetGoalTransform == null)
            {
                var sim = FindObjectOfType<GoalNetSimulation>();
                if (sim != null) targetGoalTransform = sim.transform;
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                SetBookmarkView(new Vector3(-2.2f, 2.1f, -8.5f), new Vector3(0f, 1.25f, 1.2f));
                return;
            }
            if (Input.GetKeyDown(KeyCode.G))
            {
                SetBookmarkView(new Vector3(-2.8f, 2.85f, -29.2f), new Vector3(0.0f, 1.35f, 1.0f));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F))
            {
                SetBookmarkView(new Vector3(1.55f, 1.30f, -1.05f), new Vector3(0.0f, 1.15f, 2.05f));
                return;
            }
            if (Input.GetKeyDown(KeyCode.V))
            {
                SetBookmarkView(new Vector3(5.10f, 1.45f, 2.15f), new Vector3(0.0f, 1.20f, 2.05f));
                return;
            }

            if (Input.GetMouseButton(1))
            {
                float mx = Input.GetAxis("Mouse X");
                float my = Input.GetAxis("Mouse Y");
                _yaw += mx * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - my * lookSensitivity, -86f, 86f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            if (Input.GetMouseButton(2))
            {
                float mx = Input.GetAxis("Mouse X");
                float my = Input.GetAxis("Mouse Y");
                transform.position += (-transform.right * mx - transform.up * my) * (panSpeed * 60f * dt * 2.5f);
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 1e-4f)
            {
                float zoomScale = Input.GetKey(KeyCode.LeftControl) ? slowMultiplier : 1f;
                transform.position += transform.forward * (scroll * scrollZoomSpeed * 0.25f * zoomScale);
            }

            float h = 0f, v = 0f, upDown = 0f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.E)) upDown += 1f;
            if (Input.GetKey(KeyCode.Q)) upDown -= 1f;

            Vector3 moveDir = transform.forward * v + transform.right * h + Vector3.up * upDown;
            if (moveDir.sqrMagnitude > 1e-4f)
            {
                if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
                float spd = moveSpeed;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) spd *= fastMultiplier;
                else if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) spd *= slowMultiplier;
                transform.position += moveDir * (spd * dt);
            }

            Vector3 pos = transform.position;
            if (pos.y < minGroundHeight)
            {
                pos.y = minGroundHeight;
                transform.position = pos;
            }
        }
    }
}
