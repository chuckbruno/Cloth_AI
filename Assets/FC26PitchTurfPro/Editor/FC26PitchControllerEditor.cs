using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FC26PitchTurfPro.EditorTools
{
    [CustomEditor(typeof(FC26PitchController))]
    public class FC26PitchControllerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var ctrl = (FC26PitchController)target;

            DrawHeaderAndStatsBox(ctrl);
            DrawUrpShadowHealthWarning();

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck())
            {
                ctrl.ApplyColorThemeIfPreset();
                ctrl.RebuildPitchGround(forceRebuildMesh: true);
                ctrl.SyncAllMaterialProperties();
                EditorUtility.SetDirty(ctrl);
                SceneView.RepaintAll();
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rebuild Pitch Mesh & Collider", GUILayout.Height(26f)))
            {
                Undo.RecordObject(ctrl, "Rebuild FC26 Pitch");
                ctrl.RebuildPitchGround(forceRebuildMesh: true);
                ctrl.RebuildProceduralTuftMesh();
                ctrl.SyncAllMaterialProperties();
                EditorUtility.SetDirty(ctrl);
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Refresh Grass Shaders", GUILayout.Height(26f)))
            {
                ctrl.SyncAllMaterialProperties();
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();
        }

        private static void DrawHeaderAndStatsBox(FC26PitchController ctrl)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
            EditorGUILayout.LabelField("FC26 Pitch Turf Pro — Hybrid Stadium Grass Engine", titleStyle);

            var rings = ctrl.ActiveRingSettings;
            int drawCalls = !ctrl.enable3DGrassBlades ? 0 : (1 + (rings.enableRing1 ? 1 : 0) + (rings.enableRing2 ? 1 : 0));
            Mesh activeMesh = ctrl.ActiveGrassMesh;
            int trisPerInstance = activeMesh != null ? (int)(activeMesh.GetIndexCount(0) / 3) : 44;
            int totalSubmitted = ctrl.TotalSubmittedInstances;
            int estVisibleInstances = ctrl.enableGpuFrustumCulling ? Mathf.RoundToInt(totalSubmitted * 0.22f) : Mathf.RoundToInt(totalSubmitted * 0.58f);
            int estVisibleBlades = estVisibleInstances * (ctrl.customGrassBladeMesh != null ? 1 : ctrl.bladesPerMicroPatch);
            int estVisibleTris = estVisibleInstances * trisPerInstance;

            string meshSlotStatus = ctrl.customGrassBladeMesh != null
                ? $"Custom Mesh ({ctrl.customGrassBladeMesh.name})"
                : $"Procedural {ctrl.bladesPerMicroPatch}-Blade Micro-Sod Patch";

            string texSlotStatus = ctrl.customGrassBladeAlbedoAlpha != null
                ? $"Custom Blade Texture ({ctrl.customGrassBladeAlbedoAlpha.name})"
                : "Procedural Anisotropic Chlorophyll + Rib Shade";

            EditorGUILayout.LabelField("Blade Mesh Source:", meshSlotStatus, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Close-Up Carpet Density:", $"~{ctrl.HeroBladesPerSquareMeter:N0} 3D blades / m²", EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Blade Shading Source:", texSlotStatus, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("GPU Grass Draw Calls:", $"{drawCalls} Procedural Instanced Calls (3-Ring LOD, 0 CPU GC)", EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Est. On-Screen Grass:", $"~{estVisibleBlades:N0} blades (~{estVisibleTris / 1000f:F0}k tris)", EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
        }

        public static void DrawUrpShadowHealthWarning()
        {
            if (FC26PitchController.IsUrpShadowDistanceTooShort(out float currentShadowDist))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(
                    $"当前 URP 渲染管线的 Shadow Distance 仅为 {currentShadowDist:F1} 米！这会导致稍远处的草地无法显示球门、足球或球员投射的阴影。点击下方按钮一键调整为球场推荐值 (95米 / 4级联)。",
                    MessageType.Warning);

                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.72f, 0.25f, 1f);
                if (GUILayout.Button("一键优化 URP 球场阴影距离 (95m + 4 Cascades)", GUILayout.Height(28f)))
                {
                    FixAndSaveUrpShadowAssets();
                }
                GUI.backgroundColor = prev;
            }
        }

        public static void FixAndSaveUrpShadowAssets()
        {
            FC26PitchController.ConfigureOptimalUrpStadiumShadows(95f, 4);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset gUrp)
            {
                EditorUtility.SetDirty(gUrp);
            }
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset qUrp)
            {
                EditorUtility.SetDirty(qUrp);
            }
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            Debug.Log("[FC26PitchTurfPro] Configured URP Shadow Distance = 95m, Cascade Count = 4 for crisp stadium turf shadows.");
        }
    }
}
