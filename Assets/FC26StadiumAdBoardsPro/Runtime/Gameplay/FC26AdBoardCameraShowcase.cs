using System;
using System.Reflection;
using UnityEngine;

namespace FC26StadiumAdBoardsPro
{
    public enum FC26AdBoardCameraShot
    {
        FreeManualFly = 0,
        Shot1_UltraMacroRGBDiodes = 1,
        Shot2_MacroToWidePullBack = 2,
        Shot3_LowTouchlineGrassDolly = 3,
        Shot4_CornerGoalDualRibbon = 4,
        Shot5_TVBroadcastWidePanorama = 5,
        Shot6_RearSteelStrutsDolly = 6
    }

    /// <summary>
    /// 6-Shot Cinematic Showcase Director & Interactive HUD for FC26 Stadium Perimeter LED Ad-Boards:
    /// - Shot 1: Ultra-Macro 42cm Lateral Slider (discrete R/G/B SMD diodes & horizontal louver grain)
    /// - Shot 2: Signature Pull-Back Zoom (38cm RGB diodes -> 15.5m wide scrolling & blinds reveal!)
    /// - Shot 3: Low Touchline Grass-Tip Dolly (gliding along 3D grass watching blinds & drum-roll wipes)
    /// - Shot 4: Penalty Corner Diagonal Orbit (dual-side beveled corner continuous scrolling)
    /// - Shot 5: Elevated TV Broadcast Panorama (full 360° stadium ribbon macro flow)
    /// - Shot 6: Rear A-Frame Galvanized Steel Struts & Safety Cushion Dolly
    /// Automatically yields to manual WASD / Right-Mouse fly camera whenever user moves manually!
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(Camera))]
    public class FC26AdBoardCameraShowcase : MonoBehaviour
    {
        public FC26StadiumAdBoardController adBoardController;
        public bool showAdBoardControlsHint = true;

        [Header("Showcase Director Settings")]
        [Tooltip("进入 Play 模式时自动启动多机位导播巡礼（从微距灯珠拉远到全景，再轮播其余镜头；按任意方向键或右键立即切换为自由飞行）。")]
        public bool autoStartTourOnPlay = true;

        [Range(5.0f, 20.0f)]
        public float autoTourSecondsPerShot = 9.5f;

        public FC26AdBoardCameraShot activeShot = FC26AdBoardCameraShot.Shot2_MacroToWidePullBack;
        public bool autoTourEnabled = true;

        private Camera _cam;
        private float _shotElapsed;
        private float _tourElapsed;
        private float _defaultFov = 42f;

        // Smoothed camera pose for silky transitions between shots
        private Vector3 _curPos;
        private Quaternion _curRot;
        private float _curFov = 42f;
        private bool _poseInitialized;

        // Soft reflection sync with FC26StadiumCameraShowcase (if present on Main Camera)
        private Component _pitchCamShowcase;
        private MethodInfo _syncViewMethod;

        private static readonly FC26AdBoardCameraShot[] TourSequence =
        {
            FC26AdBoardCameraShot.Shot2_MacroToWidePullBack,
            FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes,
            FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly,
            FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon,
            FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama,
            FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly
        };
        private int _tourIndex;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null)
            {
                _defaultFov = _cam.fieldOfView;
                if (_cam.nearClipPlane > 0.02f) _cam.nearClipPlane = 0.02f;
            }
            BindPitchCameraSoft();
        }

        private void Start()
        {
            if (adBoardController == null)
            {
                adBoardController = FindObjectOfType<FC26StadiumAdBoardController>();
            }
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null && _cam.nearClipPlane > 0.02f) _cam.nearClipPlane = 0.02f;

            _curPos = transform.position;
            _curRot = transform.rotation;
            _curFov = _cam != null ? _cam.fieldOfView : 42f;
            _poseInitialized = true;

            if (autoStartTourOnPlay)
            {
                autoTourEnabled = true;
                _tourIndex = 0;
                SelectShot(TourSequence[0], keepAutoTour: true, instantSnap: true);
            }
        }

        private void BindPitchCameraSoft()
        {
            Component[] comps = GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] == null) continue;
                Type t = comps[i].GetType();
                if (t.Name == "FC26StadiumCameraShowcase")
                {
                    _pitchCamShowcase = comps[i];
                    _syncViewMethod = t.GetMethod("SetCameraView", BindingFlags.Public | BindingFlags.Instance);
                    break;
                }
            }
        }

        public void SelectShot(FC26AdBoardCameraShot shot, bool keepAutoTour = false, bool instantSnap = false)
        {
            activeShot = shot;
            autoTourEnabled = keepAutoTour;
            _shotElapsed = 0f;
            _tourElapsed = 0f;

            if (shot == FC26AdBoardCameraShot.FreeManualFly)
            {
                if (_cam != null) _cam.fieldOfView = _defaultFov;
                SyncPitchCameraAngles();
                return;
            }

            if (instantSnap && adBoardController != null)
            {
                EvaluateShotTarget(adBoardController, shot, 0f, out Vector3 targetPos, out Vector3 lookAt, out float targetFov);
                _curPos = targetPos;
                _curRot = Quaternion.LookRotation((lookAt - targetPos).normalized, Vector3.up);
                _curFov = targetFov;
                ApplyPoseToCamera(_curPos, _curRot, _curFov);
                SyncPitchCameraAngles();
            }
        }

        private void SyncPitchCameraAngles()
        {
            if (_pitchCamShowcase != null && _syncViewMethod != null)
            {
                Vector3 pos = transform.position;
                Vector3 lookAt = pos + transform.forward * 5.0f;
                try { _syncViewMethod.Invoke(_pitchCamShowcase, new object[] { pos, lookAt, activeShot.ToString() }); }
                catch { }
            }
        }

        private static bool IsManualInputTriggered()
        {
            return Input.GetMouseButton(1)
                || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A)
                || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D)
                || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.E)
                || Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Alpha6)
                || Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Alpha8);
        }

        private void LateUpdate()
        {
            if (adBoardController == null)
            {
                adBoardController = FindObjectOfType<FC26StadiumAdBoardController>();
                if (adBoardController == null) return;
            }

            if (!_poseInitialized)
            {
                _curPos = transform.position;
                _curRot = transform.rotation;
                _curFov = _cam != null ? _cam.fieldOfView : 42f;
                _poseInitialized = true;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0005f, 0.05f);

            // Yield immediately to user manual fly-cam or grass bookmarks [5-8]!
            if (activeShot != FC26AdBoardCameraShot.FreeManualFly && IsManualInputTriggered())
            {
                SelectShot(FC26AdBoardCameraShot.FreeManualFly, keepAutoTour: false);
                return;
            }

            // Keyboard Shortcuts for the 6 Showcase Shots + Auto-Tour [P]
            if (Input.GetKeyDown(KeyCode.Alpha9)) SelectShot(FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes, false);
            else if (Input.GetKeyDown(KeyCode.Alpha0)) SelectShot(FC26AdBoardCameraShot.Shot2_MacroToWidePullBack, false);
            else if (Input.GetKeyDown(KeyCode.Minus))  SelectShot(FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly, false);
            else if (Input.GetKeyDown(KeyCode.Equals)) SelectShot(FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon, false);
            else if (Input.GetKeyDown(KeyCode.LeftBracket))  SelectShot(FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama, false);
            else if (Input.GetKeyDown(KeyCode.RightBracket)) SelectShot(FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly, false);
            else if (Input.GetKeyDown(KeyCode.P))
            {
                if (!autoTourEnabled)
                {
                    _tourIndex = 0;
                    SelectShot(TourSequence[0], keepAutoTour: true);
                }
                else
                {
                    SelectShot(FC26AdBoardCameraShot.FreeManualFly, keepAutoTour: false);
                }
            }

            // [B] Cycle LED Broadcast Transition Style
            if (Input.GetKeyDown(KeyCode.B))
            {
                adBoardController.transitionStyle = (FC26LEDTransitionStyle)(((int)adBoardController.transitionStyle + 1) % 8);
                adBoardController.SyncMaterialProperties();
            }

            // [V] Toggle Continuous Slow Flow (Hold = 0s) vs Flow + 2.5s Stationary Hold
            if (Input.GetKeyDown(KeyCode.V))
            {
                adBoardController.staticHoldDuration = (adBoardController.staticHoldDuration > 0.05f) ? 0.0f : 2.5f;
                adBoardController.SyncMaterialProperties();
            }

            // [N] Cycle Perimeter Layout (Single Loop / Open South / Premier League Double-Row)
            if (Input.GetKeyDown(KeyCode.N))
            {
                adBoardController.perimeterLayout = (FC26AdBoardPerimeterLayout)(((int)adBoardController.perimeterLayout + 1) % 3);
                adBoardController.RebuildPerimeterBoards(forceRebuildMesh: true);
            }

            if (activeShot == FC26AdBoardCameraShot.FreeManualFly)
            {
                _curPos = transform.position;
                _curRot = transform.rotation;
                if (_cam != null) _curFov = _cam.fieldOfView;
                return;
            }

            // Advance Auto-Tour Director if active
            _shotElapsed += dt;
            if (autoTourEnabled)
            {
                _tourElapsed += dt;
                float shotDuration = (activeShot == FC26AdBoardCameraShot.Shot2_MacroToWidePullBack)
                    ? Mathf.Max(11.5f, autoTourSecondsPerShot)
                    : autoTourSecondsPerShot;

                if (_tourElapsed >= shotDuration)
                {
                    _tourIndex = (_tourIndex + 1) % TourSequence.Length;
                    activeShot = TourSequence[_tourIndex];
                    _shotElapsed = 0f;
                    _tourElapsed = 0f;
                    // Crisp cinema cut when switching between far-apart stadium positions in Auto-Tour
                    EvaluateShotTarget(adBoardController, activeShot, 0f, out Vector3 cutPos, out Vector3 cutLook, out float cutFov);
                    _curPos = cutPos;
                    _curRot = Quaternion.LookRotation((cutLook - cutPos).normalized, Vector3.up);
                    _curFov = cutFov;
                }
            }

            EvaluateShotTarget(adBoardController, activeShot, _shotElapsed, out Vector3 desiredPos, out Vector3 desiredLook, out float desiredFov);
            Quaternion desiredRot = Quaternion.LookRotation((desiredLook - desiredPos).normalized, Vector3.up);

            float blend = 1f - Mathf.Exp(-6.5f * dt);
            _curPos = Vector3.Lerp(_curPos, desiredPos, blend);
            _curRot = Quaternion.Slerp(_curRot, desiredRot, blend);
            _curFov = Mathf.Lerp(_curFov, desiredFov, blend);

            ApplyPoseToCamera(_curPos, _curRot, _curFov);
        }

        private void ApplyPoseToCamera(Vector3 pos, Quaternion rot, float fov)
        {
            transform.SetPositionAndRotation(pos, rot);
            if (_cam != null)
            {
                _cam.fieldOfView = fov;
                if (_cam.nearClipPlane > 0.02f) _cam.nearClipPlane = 0.02f;
            }
        }

        /// <summary>
        /// Evaluates world-space camera position, lookAt target, and FOV for each of the 6 showcase shots.
        /// Also callable from Editor Inspector buttons at timeSec = 0 (or pull-back midpoint) for instant framing!
        /// </summary>
        public static void EvaluateShotTarget(
            FC26StadiumAdBoardController ctrl,
            FC26AdBoardCameraShot shot,
            float t,
            out Vector3 worldPos,
            out Vector3 worldLookAt,
            out float fov)
        {
            Transform root = ctrl.transform;
            float halfW = ctrl.pitchWidth * 0.5f;
            float halfL = ctrl.pitchLength * 0.5f;
            float bx = halfW + ctrl.boardDimensions.touchlineOffsetFromLine;
            float bz = halfL + ctrl.boardDimensions.goalLineOffsetFromLine;
            float H = ctrl.boardDimensions.boardHeight;

            switch (shot)
            {
                case FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes:
                {
                    // 43cm Ultra-Close Telephoto Macro Slider along West Touchline LED Ribbon:
                    // Resolves discrete R|G|B SMD sub-pixel diodes (~38 screen px per LED!) & black horizontal louvers!
                    float slideZ = Mathf.Sin(t * 0.28f) * 1.35f + 6.0f;
                    worldPos = root.TransformPoint(new Vector3(-bx + 0.44f, H * 0.54f, slideZ));
                    worldLookAt = root.TransformPoint(new Vector3(-bx - 0.03f, H * 0.51f, slideZ + 0.16f));
                    fov = 27f;
                    break;
                }

                case FC26AdBoardCameraShot.Shot2_MacroToWidePullBack:
                {
                    // Signature Pull-Back Reveal (12s ping-pong cycle):
                    // 0..2.0s: Locked 38cm away on glowing RGB SMD diodes & louvers
                    // 2.0..8.5s: Smooth cinematic dolly pull-back across 3D grass to 15.5m wide view!
                    // 8.5..12.0s: Holds wide view to showcase slow scrolling & full-ribbon blinds/drum-roll wipes!
                    float cycle = Mathf.PingPong(t, 11.5f);
                    float pull01 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cycle - 2.0f) / 6.5f));
                    // Extra quintic smoothing so departure from 38cm macro is ultra-gentle
                    pull01 = pull01 * pull01 * (3f - 2f * pull01);

                    Vector3 closePos = new Vector3(-bx + 0.40f, H * 0.52f, 10.2f);
                    Vector3 closeLook = new Vector3(-bx - 0.03f, H * 0.50f, 10.32f);

                    Vector3 widePos = new Vector3(-bx + 15.2f, 2.25f, 2.5f);
                    Vector3 wideLook = new Vector3(-bx - 0.2f, H * 0.55f, 15.5f);

                    // Non-linear distance curve so camera spends plenty of detail time in the 0.4m..3.5m zone!
                    float curvedPull = Mathf.Pow(pull01, 1.45f);
                    worldPos = root.TransformPoint(Vector3.Lerp(closePos, widePos, curvedPull));
                    worldLookAt = root.TransformPoint(Vector3.Lerp(closeLook, wideLook, curvedPull));
                    fov = Mathf.Lerp(26f, 40f, curvedPull);
                    break;
                }

                case FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly:
                {
                    // Low Grass-Tip Tracking Dolly (y = 0.52m, 2.8m from LED face):
                    // Foreground 3D grass blades + cascading Vertical Blinds & Vertical Drum-Roll down the touchline!
                    float zTrack = Mathf.Lerp(-8.0f, 26.0f, 0.5f + 0.5f * Mathf.Sin(t * 0.14f - 1.2f));
                    worldPos = root.TransformPoint(new Vector3(-bx + 2.85f, 0.50f, zTrack));
                    worldLookAt = root.TransformPoint(new Vector3(-bx - 0.05f, H * 0.52f, zTrack + 8.8f));
                    fov = 36f;
                    break;
                }

                case FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon:
                {
                    // Penalty-Box Corner Diagonal Orbit:
                    // Frames FIFA Goal Net + 45° Beveled Corner + North & East LED Ribbons scrolling in unison!
                    float sway = Mathf.Sin(t * 0.25f) * 3.2f;
                    worldPos = root.TransformPoint(new Vector3(halfW - 11.5f + sway, 1.75f, halfL - 14.5f));
                    worldLookAt = root.TransformPoint(new Vector3(bx - 2.2f, H * 0.58f, bz - 1.8f));
                    fov = 38f;
                    break;
                }

                case FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama:
                {
                    // Elevated TV Broadcast Gantry Panorama:
                    // Wide view of West, North, and East LED perimeter ribbons scrolling & wiping across the stadium!
                    float panX = Mathf.Sin(t * 0.18f) * 8.5f;
                    worldPos = root.TransformPoint(new Vector3(-16.0f + panX, 16.5f, -12.0f));
                    worldLookAt = root.TransformPoint(new Vector3(4.5f, 0.35f, 26.0f));
                    fov = 36f;
                    break;
                }

                case FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly:
                default:
                {
                    // Rear Structural Hardware & Top Cushion Dolly:
                    // Glides behind North Goal-Back boards showing galvanized steel A-frame struts, power boxes & truss shadows!
                    float slideX = Mathf.Sin(t * 0.22f) * 6.0f - 4.0f;
                    worldPos = root.TransformPoint(new Vector3(slideX, 1.16f, bz + 2.55f));
                    worldLookAt = root.TransformPoint(new Vector3(slideX + 4.8f, H * 0.48f, bz - 0.15f));
                    fov = 39f;
                    break;
                }
            }
        }

        public static string GetShotTitleCN(FC26AdBoardCameraShot shot)
        {
            switch (shot)
            {
                case FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes:   return "1:超微距灯珠颗粒";
                case FC26AdBoardCameraShot.Shot2_MacroToWidePullBack:   return "2:灯珠拉远至全景";
                case FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly:return "3:草尖低机位跟拍";
                case FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon:  return "4:球门转角联动";
                case FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama:return "5:高空转播全景";
                case FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly:  return "6:背部A字钢架";
                default: return "自由飞行 (WASD/右键)";
            }
        }

        private void OnGUI()
        {
            if (!showAdBoardControlsHint || adBoardController == null) return;

            GUIStyle box = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                richText = true,
                padding = new RectOffset(10, 10, 7, 7)
            };
            GUI.backgroundColor = new Color(0.04f, 0.09f, 0.16f, 0.86f);

            Rect panelRect = new Rect(14f, 14f, 790f, 84f);
            string modeLabel = autoTourEnabled
                ? $"🎬 自动巡礼中 ({GetShotTitleCN(activeShot)})"
                : GetShotTitleCN(activeShot);
            string timingTag = $"慢流 {adBoardController.scrollDuration:F1}s + 停 {adBoardController.staticHoldDuration:F1}s + 切换 {adBoardController.transitionDuration:F2}s";

            string header =
                $"<b>球场 LED 广告牌展示导播台</b>  |  当前机位: <color=#66E8FF><b>{modeLabel}</b></color>  |  节奏: <b>{timingTag}</b>  |  转场: <b>{adBoardController.transitionStyle}</b>\n" +
                "<color=#BFD8EA>点击下方按钮一键切镜（或按 [9][0][-][=][[][]]，按 [P] 自动巡礼，按 [B] 换转场，按右键/WASD 随时自由飞行）：</color>";
            GUI.Box(panelRect, header, box);

            // Clickable Shot Buttons Bar right inside the panel!
            float btnY = panelRect.y + 52f;
            float btnX = panelRect.x + 8f;
            float btnH = 24f;

            DrawHudButton(ref btnX, btnY, 92f, btnH, autoTourEnabled ? "● 自动巡礼[P]" : "▶ 自动巡礼[P]", autoTourEnabled, () =>
            {
                _tourIndex = 0;
                SelectShot(TourSequence[0], keepAutoTour: true);
            });

            DrawShotButton(ref btnX, btnY, 108f, btnH, "1:微距灯珠[9]", FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes);
            DrawShotButton(ref btnX, btnY, 114f, btnH, "2:近拉远变焦[0]", FC26AdBoardCameraShot.Shot2_MacroToWidePullBack);
            DrawShotButton(ref btnX, btnY, 108f, btnH, "3:低机位滑轨[-]", FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly);
            DrawShotButton(ref btnX, btnY, 104f, btnH, "4:球门转角[=]", FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon);
            DrawShotButton(ref btnX, btnY, 104f, btnH, "5:转播全景[[]", FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama);
            DrawShotButton(ref btnX, btnY, 102f, btnH, "6:背部钢架[]]", FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly);
        }

        private void DrawShotButton(ref float x, float y, float w, float h, string label, FC26AdBoardCameraShot shot)
        {
            bool isSelected = !autoTourEnabled && activeShot == shot;
            DrawHudButton(ref x, y, w, h, label, isSelected, () => SelectShot(shot, keepAutoTour: false));
        }

        private static void DrawHudButton(ref float x, float y, float w, float h, string label, bool active, Action onClick)
        {
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = active
                ? new Color(0.16f, 0.72f, 0.96f, 0.96f)
                : new Color(0.16f, 0.23f, 0.32f, 0.92f);

            GUIStyle btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 11 };
            if (GUI.Button(new Rect(x, y, w, h), label, btnStyle))
            {
                onClick?.Invoke();
            }
            GUI.backgroundColor = prev;
            x += w + 5f;
        }
    }
}
