using UnityEditor;
using UnityEngine;

namespace GoalNetPhysicsPro.EditorTools
{
    [CustomEditor(typeof(GoalNetSimulation))]
    public class GoalNetSimulationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var sim = (GoalNetSimulation)target;

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("GoalNet Physics Pro — Quick Feel Presets", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            DrawPresetButton(sim, GoalNetStylePreset.MatchTight, "MatchTight (EPL)");
            DrawPresetButton(sim, GoalNetStylePreset.FC26Plush, "FC26Plush (Broadcast)");
            DrawPresetButton(sim, GoalNetStylePreset.StreetLoose, "StreetLoose (Heavy)");
            EditorGUILayout.EndHorizontal();

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Reset & Settle Net to Equilibrium", GUILayout.Height(24f)))
                {
                    if (sim.preSettleOnAwake) sim.PreSettleNetToEquilibrium(240);
                    else sim.ResetNetToRestPose();
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);
            DrawDefaultInspector();

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Live XPBD + Burst Telemetry", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Burst Native Kernel:", sim.LastBurstNativeActive ? "ACTIVE (SIMD4 + AVX2/NEON)" : "Managed Fallback");
                EditorGUILayout.LabelField("Physics Step Time:", $"{sim.LastStepTimeMs:F3} ms");
                EditorGUILayout.LabelField("Welded Particles / Constraints:", $"{sim.SimVertexCount} pts / {sim.ConstraintCount} cons");
                EditorGUILayout.LabelField("Current Pocket Depth:", $"{sim.LastBallPocketDepthM:F3} m");
                EditorGUILayout.LabelField("Max Rest Displacement:", $"{sim.LastMaxRestDisplacementM:F3} m");
                EditorGUILayout.LabelField("NaN / Stability Check:", sim.LastHasNaN ? "WARNING: NaN Detected" : "PASS (0 NaNs)");
                EditorGUILayout.EndVertical();
                Repaint();
            }
        }

        private static void DrawPresetButton(GoalNetSimulation sim, GoalNetStylePreset preset, string label)
        {
            bool isCurrent = !sim.useCustomSolverParams && sim.activePreset == preset;
            Color prevBg = GUI.backgroundColor;
            if (isCurrent) GUI.backgroundColor = new Color(0.35f, 0.85f, 0.55f, 1f);

            if (GUILayout.Button(label, GUILayout.Height(26f)))
            {
                Undo.RecordObject(sim, "Select Goal Net Preset");
                sim.SetPreset(preset, true);
                EditorUtility.SetDirty(sim);
            }
            GUI.backgroundColor = prevBg;
        }
    }

    [CustomEditor(typeof(ProceduralGoalNetGenerator))]
    public class ProceduralGoalNetGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var gen = (ProceduralGoalNetGenerator)target;

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Standard Goal Dimensions", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            DrawSizeButton(gen, GoalSizePreset.FIFA_11v11, "FIFA 11v11 (7.32m)");
            DrawSizeButton(gen, GoalSizePreset.Youth_7v7, "Youth 7v7 (5.0m)");
            DrawSizeButton(gen, GoalSizePreset.Futsal_5v5, "Futsal 5v5 (3.0m)");
            DrawSizeButton(gen, GoalSizePreset.Custom, "Custom");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.30f, 0.72f, 1.0f, 1f);
            if (GUILayout.Button("Rebuild Procedural Goal & Net Mesh", GUILayout.Height(28f)))
            {
                Undo.RecordObject(gen, "Rebuild Procedural Goal & Net");
                gen.RebuildGoalAndNet();
                EditorUtility.SetDirty(gen);
            }
            GUI.backgroundColor = prev;
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);
            DrawDefaultInspector();
        }

        private static void DrawSizeButton(ProceduralGoalNetGenerator gen, GoalSizePreset size, string label)
        {
            bool active = gen.sizePreset == size;
            Color prev = GUI.backgroundColor;
            if (active) GUI.backgroundColor = new Color(0.35f, 0.85f, 0.55f, 1f);
            if (GUILayout.Button(label, GUILayout.Height(24f)))
            {
                Undo.RecordObject(gen, "Change Goal Size Preset");
                gen.ApplySizePresetValues(size);
                gen.RebuildGoalAndNet();
                EditorUtility.SetDirty(gen);
            }
            GUI.backgroundColor = prev;
        }
    }
}
