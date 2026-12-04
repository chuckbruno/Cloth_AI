using UnityEditor;
using UnityEngine;

namespace FC26StadiumAdBoardsPro.EditorTools
{
    [CustomEditor(typeof(FC26StadiumAdBoardController))]
    public class FC26StadiumAdBoardControllerEditor : Editor
    {
        private FC26AdBoardPerimeterLayout _prevLayout;
        private float _prevPitchW, _prevPitchL;
        private bool _prevStruts, _prevCol;
        private FC26AdBoardDimensions _prevDims;

        private void OnEnable()
        {
            var ctrl = (FC26StadiumAdBoardController)target;
            if (ctrl != null) SnapshotGeometryState(ctrl);
        }

        private void SnapshotGeometryState(FC26StadiumAdBoardController ctrl)
        {
            _prevLayout = ctrl.perimeterLayout;
            _prevPitchW = ctrl.pitchWidth;
            _prevPitchL = ctrl.pitchLength;
            _prevStruts = ctrl.generateRearSteelStruts;
            _prevCol = ctrl.enableBallBounceCollider;
            _prevDims = ctrl.boardDimensions;
        }

        private bool HasGeometryChanged(FC26StadiumAdBoardController ctrl)
        {
            return _prevLayout != ctrl.perimeterLayout
                || !Mathf.Approximately(_prevPitchW, ctrl.pitchWidth)
                || !Mathf.Approximately(_prevPitchL, ctrl.pitchLength)
                || _prevStruts != ctrl.generateRearSteelStruts
                || _prevCol != ctrl.enableBallBounceCollider
                || !Mathf.Approximately(_prevDims.boardHeight, ctrl.boardDimensions.boardHeight)
                || !Mathf.Approximately(_prevDims.cabinetModuleLength, ctrl.boardDimensions.cabinetModuleLength)
                || !Mathf.Approximately(_prevDims.backwardTiltDegrees, ctrl.boardDimensions.backwardTiltDegrees)
                || !Mathf.Approximately(_prevDims.touchlineOffsetFromLine, ctrl.boardDimensions.touchlineOffsetFromLine)
                || !Mathf.Approximately(_prevDims.goalLineOffsetFromLine, ctrl.boardDimensions.goalLineOffsetFromLine)
                || !Mathf.Approximately(_prevDims.cornerBevelLength, ctrl.boardDimensions.cornerBevelLength)
                || !Mathf.Approximately(_prevDims.bannerRepeatLength, ctrl.boardDimensions.bannerRepeatLength);
        }

        public override void OnInspectorGUI()
        {
            var ctrl = (FC26StadiumAdBoardController)target;

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("FC26 Stadium Perimeter LED Ad-Boards Pro", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "3D 模块化球场 LED 广告围挡（防撞圆弧顶垫 + 遮阳格栅 + 背部镀锌 A 字钢架 + 近景 RGB 灯珠矩阵 + 百叶窗/滚筒切换）",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("重新生成 3D 围挡网格", GUILayout.Height(25f)))
            {
                Undo.RecordObject(ctrl, "Rebuild FC26 Stadium LED Ad-Boards");
                ctrl.RebuildPerimeterBoards(forceRebuildMesh: true);
                SnapshotGeometryState(ctrl);
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("打开球场广告牌向导...", GUILayout.Height(25f)))
            {
                FC26AdBoardSetupWizardWindow.OpenWizard();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            // =================================================================
            // Quick Chinese Timing & Transition Panel (in Real Seconds!)
            // =================================================================
            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("⏱ 广告滚动速度与切换时长控制（单位：秒）", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            float newSpeed = EditorGUILayout.Slider("横向流动速度 (慢速约0.038)", ctrl.horizontalScrollSpeed, -0.25f, 0.25f);
            float newScrollDur = EditorGUILayout.Slider("横向滚动时长 (秒)", ctrl.scrollDuration, 0.0f, 30.0f);
            float newHoldDur = EditorGUILayout.Slider("静止停留时长 (秒, 0=常流)", ctrl.staticHoldDuration, 0.0f, 20.0f);
            float newTransDur = EditorGUILayout.Slider("百叶窗/滚筒切换时长 (秒)", ctrl.transitionDuration, 0.40f, 4.0f);
            var newStyle = (FC26LEDTransitionStyle)EditorGUILayout.EnumPopup("转场切换模式", ctrl.transitionStyle);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ctrl, "Adjust AdBoard Timing");
                ctrl.horizontalScrollSpeed = newSpeed;
                ctrl.scrollDuration = newScrollDur;
                ctrl.staticHoldDuration = newHoldDur;
                ctrl.transitionDuration = newTransDur;
                ctrl.transitionStyle = newStyle;
                ctrl.SyncMaterialProperties();
                EditorUtility.SetDirty(ctrl);
                SceneView.RepaintAll();
            }

            float metersPerSec = Mathf.Abs(ctrl.horizontalScrollSpeed) * ctrl.boardDimensions.bannerRepeatLength;
            EditorGUILayout.HelpBox(
                $"当前节奏：横向慢流 {ctrl.scrollDuration:F1} 秒（约 {metersPerSec:F2} 米/秒） + " +
                $"静止停留 {ctrl.staticHoldDuration:F1} 秒 + 转场切换 {ctrl.transitionDuration:F2} 秒 " +
                $"= 单条总计 {ctrl.TotalSlotCycleSeconds:F2} 秒",
                MessageType.None);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("预设：慢流 3.5秒 + 切换", GUILayout.Height(22f)))
            {
                ApplyTimingPreset(ctrl, 0.038f, 3.5f, 0.0f, 1.35f);
            }
            if (GUILayout.Button("预设：慢流 5.0秒 + 切换", GUILayout.Height(22f)))
            {
                ApplyTimingPreset(ctrl, 0.036f, 5.0f, 0.0f, 1.40f);
            }
            if (GUILayout.Button("预设：慢流 3.5秒 → 停2.5秒", GUILayout.Height(22f)))
            {
                ApplyTimingPreset(ctrl, 0.042f, 3.5f, 2.5f, 1.35f);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            // =================================================================
            // 1-Click Showcase Camera Bookmarks (Frames BOTH SceneView & MainCam!)
            // =================================================================
            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("🎥 展示镜头一键切镜预览（同步对焦 Scene 与 Game 视角）", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("1: 超微距灯珠颗粒", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot1_UltraMacroRGBDiodes, 0f);
            if (GUILayout.Button("2: 近景切角拉远", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot2_MacroToWidePullBack, 4.2f);
            if (GUILayout.Button("3: 边线草尖低机位", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot3_LowTouchlineGrassDolly, 0f);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("4: 禁区球门转角", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot4_CornerGoalDualRibbon, 0f);
            if (GUILayout.Button("5: 高空转播大远景", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot5_TVBroadcastWidePanorama, 0f);
            if (GUILayout.Button("6: 背部A字钢架", GUILayout.Height(23f)))
                FocusShowcaseShot(ctrl, FC26AdBoardCameraShot.Shot6_RearSteelStrutsDolly, 0f);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck())
            {
                if (HasGeometryChanged(ctrl))
                {
                    ctrl.RebuildPerimeterBoards(forceRebuildMesh: true);
                    SnapshotGeometryState(ctrl);
                }
                else
                {
                    ctrl.SyncMaterialProperties();
                }
                EditorUtility.SetDirty(ctrl);
                SceneView.RepaintAll();
            }
        }

        private static void ApplyTimingPreset(
            FC26StadiumAdBoardController ctrl,
            float speed,
            float scrollSec,
            float holdSec,
            float transSec)
        {
            Undo.RecordObject(ctrl, "Apply AdBoard Timing Preset");
            ctrl.horizontalScrollSpeed = speed;
            ctrl.scrollDuration = scrollSec;
            ctrl.staticHoldDuration = holdSec;
            ctrl.transitionDuration = transSec;
            ctrl.transitionStyle = FC26LEDTransitionStyle.AutoDirectorCycle;
            ctrl.SyncMaterialProperties();
            EditorUtility.SetDirty(ctrl);
            SceneView.RepaintAll();
        }

        private static void FocusShowcaseShot(FC26StadiumAdBoardController ctrl, FC26AdBoardCameraShot shot, float evalTime)
        {
            FC26AdBoardCameraShowcase.EvaluateShotTarget(ctrl, shot, evalTime, out Vector3 pos, out Vector3 lookAt, out float fov);
            Quaternion rot = Quaternion.LookRotation((lookAt - pos).normalized, Vector3.up);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam.transform, "Focus AdBoard Showcase Shot");
                mainCam.transform.SetPositionAndRotation(pos, rot);
                mainCam.fieldOfView = fov;
                if (mainCam.nearClipPlane > 0.02f) mainCam.nearClipPlane = 0.02f;
                var helper = mainCam.GetComponent<FC26AdBoardCameraShowcase>();
                if (helper != null) helper.SelectShot(shot, keepAutoTour: false, instantSnap: true);
            }

            SceneView sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                float dist = Mathf.Max(0.45f, Vector3.Distance(pos, lookAt));
                sv.LookAt(pos + (lookAt - pos).normalized * Mathf.Min(dist, 4.5f), rot, Mathf.Min(dist * 0.55f, 3.5f));
                sv.Repaint();
            }
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
