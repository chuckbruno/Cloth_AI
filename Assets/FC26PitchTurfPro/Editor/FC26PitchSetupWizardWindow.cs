using System;
using System.IO;
using GoalNetPhysicsPro;
using GoalNetPhysicsPro.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FC26PitchTurfPro.EditorTools
{
    public class FC26PitchSetupWizardWindow : EditorWindow
    {
        public const string PackageRoot = "Assets/FC26PitchTurfPro";
        public const string DemoScenePath = "Assets/FC26PitchTurfPro/Demo/Scenes/FC26_StadiumPitch_Demo.unity";
        public const string PrefabsFolder = "Assets/FC26PitchTurfPro/Prefabs";
        public const string MaterialsFolder = "Assets/FC26PitchTurfPro/Runtime/Materials";
        public const string MeshesFolder = "Assets/FC26PitchTurfPro/Runtime/Meshes";

        private FC26GrassQualityPreset _quality = FC26GrassQualityPreset.High_FC26Match;
        private FC26MowingPattern _mowing = FC26MowingPattern.ClassicTransverseStripes;
        private FC26TurfColorTheme _theme = FC26TurfColorTheme.FC26_EuropeanDaylight;
        private Mesh _customBladeMesh;
        private Texture2D _customBladeTex;
        private Texture2D _customGroundTex;
        private bool _spawnWithGoalsAndBall = true;

        [MenuItem("Tools/FC26 Pitch Turf Pro/Setup Wizard...", priority = 1)]
        public static void OpenWizard()
        {
            var win = GetWindow<FC26PitchSetupWizardWindow>("FC26 Pitch Turf Pro");
            win.minSize = new Vector2(460f, 470f);
            win.Show();
        }

        [MenuItem("Tools/FC26 Pitch Turf Pro/Build & Open FC26 Stadium Pitch Demo Scene", priority = 2)]
        public static void BuildAndOpenDemoSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildFC26StadiumDemoScene();
        }

        [MenuItem("Tools/FC26 Pitch Turf Pro/Upgrade Current Scene Turf to FC26 Grass", priority = 3)]
        public static void UpgradeCurrentSceneToFC26TurfMenu()
        {
            UpgradeCurrentSceneTurf();
        }

        [MenuItem("GameObject/3D Object/FC26 Pitch Turf Pro - FIFA 11v11 Grass Pitch", false, 12)]
        public static void CreatePitchMenuItem(MenuCommand menuCommand)
        {
            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();
            GameObject pitchGo = CreateConfiguredPitchObject(
                "FC26_StadiumPitch_11v11",
                Vector3.zero,
                FC26GrassQualityPreset.High_FC26Match,
                FC26MowingPattern.ClassicTransverseStripes,
                FC26TurfColorTheme.FC26_EuropeanDaylight,
                saveAssets: false);

            GameObjectUtility.SetParentAndAlign(pitchGo, menuCommand.context as GameObject);
            Undo.RegisterCreatedObjectUndo(pitchGo, "Create FC26 FIFA 11v11 Pitch");
            Selection.activeGameObject = pitchGo;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
            EditorGUILayout.LabelField("FC26 Pitch Turf Pro — FIFA 11v11 球场与真实草地向导", titleStyle);
            EditorGUILayout.LabelField("105m x 68m 标准足球场 + GPU实例化3D修剪草簇 + 级联软阴影 + 压草交互", EditorStyles.miniLabel);

            EditorGUILayout.Space(6f);
            FC26PitchControllerEditor.DrawUrpShadowHealthWarning();

            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("1. 画质档位与球场草纹设置", EditorStyles.boldLabel);
            _quality = (FC26GrassQualityPreset)EditorGUILayout.EnumPopup("性能与密度档位 (Quality)", _quality);
            _mowing = (FC26MowingPattern)EditorGUILayout.EnumPopup("割草条纹样式 (Mowing)", _mowing);
            _theme = (FC26TurfColorTheme)EditorGUILayout.EnumPopup("球场草色风格 (Theme)", _theme);
            _spawnWithGoalsAndBall = EditorGUILayout.Toggle("附带双球门与足球阴影压草", _spawnWithGoalsAndBall);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("2. 预留自定义资产槽位（可选，留空自动使用内置FC26程序化草）", EditorStyles.boldLabel);
            _customBladeMesh = (Mesh)EditorGUILayout.ObjectField("自定义草叶/草簇模型 (Mesh)", _customBladeMesh, typeof(Mesh), false);
            _customBladeTex = (Texture2D)EditorGUILayout.ObjectField("自定义草叶贴图 (RGBA)", _customBladeTex, typeof(Texture2D), false);
            _customGroundTex = (Texture2D)EditorGUILayout.ObjectField("自定义地表草皮贴图 (RGB)", _customGroundTex, typeof(Texture2D), false);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8f);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.24f, 0.78f, 0.44f, 1f);
            if (GUILayout.Button("在当前场景创建 FC26 标准足球场草地", GUILayout.Height(34f)))
            {
                SpawnIntoCurrentSceneFromWizard();
            }

            GUI.backgroundColor = new Color(0.28f, 0.62f, 0.92f, 1f);
            if (GUILayout.Button("一键生成并打开完整 FC26 球场演示场景 (推荐预览)", GUILayout.Height(34f)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    BuildFC26StadiumDemoScene(_quality, _mowing, _theme, _customBladeMesh, _customBladeTex, _customGroundTex);
                }
            }

            GUI.backgroundColor = prev;
            if (GUILayout.Button("将当前场景旧地面替换为 FC26 3D 草地球场", GUILayout.Height(28f)))
            {
                UpgradeCurrentSceneTurf(_quality, _mowing, _theme, _customBladeMesh, _customBladeTex, _customGroundTex);
            }
        }

        private void SpawnIntoCurrentSceneFromWizard()
        {
            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();
            GameObject pitchGo = CreateConfiguredPitchObject(
                "FC26_StadiumPitch_11v11",
                Vector3.zero,
                _quality,
                _mowing,
                _theme,
                saveAssets: false,
                _customBladeMesh,
                _customBladeTex,
                _customGroundTex);

            Undo.RegisterCreatedObjectUndo(pitchGo, "Spawn FC26 Pitch");

            if (_spawnWithGoalsAndBall)
            {
                var ctrl = pitchGo.GetComponent<FC26PitchController>();
                SpawnStadiumGoalsAndCornerFlags(pitchGo.transform, ctrl.pitchWidth, ctrl.pitchLength, spawnShooterAndBall: true);
            }

            Selection.activeGameObject = pitchGo;
            SceneView.RepaintAll();
        }

        public static void UpgradeCurrentSceneTurf(
            FC26GrassQualityPreset quality = FC26GrassQualityPreset.High_FC26Match,
            FC26MowingPattern mowing = FC26MowingPattern.ClassicTransverseStripes,
            FC26TurfColorTheme theme = FC26TurfColorTheme.FC26_EuropeanDaylight,
            Mesh customMesh = null,
            Texture2D customBladeTex = null,
            Texture2D customGroundTex = null)
        {
            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();

            // Check if there's an existing GoalNetPhysicsPro Demo old cube ground ("StadiumPitch_Environment")
            GameObject oldEnv = GameObject.Find("StadiumPitch_Environment");
            Vector3 targetPitchPos = Vector3.zero;

            var existingGoal = FindObjectOfType<ProceduralGoalNetGenerator>();
            if (existingGoal != null && Mathf.Abs(existingGoal.transform.position.z) < 1.0f)
            {
                // Align North Goal Line (+52.5m local Z) directly under the existing goal at Z=0!
                targetPitchPos = new Vector3(existingGoal.transform.position.x, 0f, existingGoal.transform.position.z - 52.5f);
            }

            if (oldEnv != null)
            {
                Undo.DestroyObjectImmediate(oldEnv);
            }

            var existingPitch = FindObjectOfType<FC26PitchController>();
            GameObject pitchGo;
            if (existingPitch != null)
            {
                pitchGo = existingPitch.gameObject;
                existingPitch.qualityPreset = quality;
                existingPitch.mowingPattern = mowing;
                existingPitch.colorTheme = theme;
                if (customMesh != null) existingPitch.customGrassBladeMesh = customMesh;
                if (customBladeTex != null) existingPitch.customGrassBladeAlbedoAlpha = customBladeTex;
                if (customGroundTex != null) existingPitch.customGroundAlbedo = customGroundTex;
                existingPitch.ApplyColorThemeIfPreset();
                existingPitch.RebuildPitchGround(true);
                existingPitch.SyncAllMaterialProperties();
            }
            else
            {
                pitchGo = CreateConfiguredPitchObject(
                    "FC26_StadiumPitch_11v11",
                    targetPitchPos,
                    quality,
                    mowing,
                    theme,
                    saveAssets: false,
                    customMesh,
                    customBladeTex,
                    customGroundTex);
                Undo.RegisterCreatedObjectUndo(pitchGo, "Upgrade to FC26 Grass Pitch");
            }

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.GetComponent<FC26StadiumCameraShowcase>() == null)
            {
                var showcase = Undo.AddComponent<FC26StadiumCameraShowcase>(mainCam.gameObject);
                showcase.pitchController = pitchGo.GetComponent<FC26PitchController>();
            }

            Selection.activeGameObject = pitchGo;
            SceneView.RepaintAll();
            Debug.Log("[FC26PitchTurfPro] Upgraded current scene ground to FC26 3D Grass Pitch.");
        }

        public static GameObject CreateConfiguredPitchObject(
            string name,
            Vector3 position,
            FC26GrassQualityPreset quality,
            FC26MowingPattern mowing,
            FC26TurfColorTheme theme,
            bool saveAssets,
            Mesh customMesh = null,
            Texture2D customBladeTex = null,
            Texture2D customGroundTex = null)
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(MeshesFolder);
            EnsureFolder(PrefabsFolder);

            var pitchGo = new GameObject(name);
            pitchGo.transform.position = position;
            pitchGo.transform.rotation = Quaternion.identity;

            var ctrl = pitchGo.AddComponent<FC26PitchController>();
            ctrl.qualityPreset = quality;
            ctrl.mowingPattern = mowing;
            ctrl.colorTheme = theme;
            ctrl.customGrassBladeMesh = customMesh;
            ctrl.customGrassBladeAlbedoAlpha = customBladeTex;
            ctrl.customGroundAlbedo = customGroundTex;
            ctrl.TryAutoBindDefaultTurfTextures();
            ctrl.ApplyColorThemeIfPreset();

            if (saveAssets)
            {
                float totalW = ctrl.pitchWidth + (ctrl.apronMargin + ctrl.outerSurroundBorder) * 2f;
                float totalL = ctrl.pitchLength + (ctrl.apronMargin + ctrl.outerSurroundBorder) * 2f;

                Mesh groundMesh = ProceduralPitchAndTuftMeshBuilder.BuildStadiumPitchMesh(totalW, totalL, 52, 76);
                string meshPath = MeshesFolder + "/Mesh_FC26_StadiumPitch.asset";
                SaveOrReplaceAsset(groundMesh, meshPath);
                Mesh savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);

                // Also save a reference 11-blade micro-sod patch mesh asset so users can inspect it or swap their own!
                Mesh tuftMesh = ProceduralPitchAndTuftMeshBuilder.BuildGrassTuftMesh(ctrl.bladesPerMicroPatch, 2, 0.155f);
                string tuftPath = MeshesFolder + "/Mesh_FC26_GrassTuft_3Blades.asset";
                SaveOrReplaceAsset(tuftMesh, tuftPath);

                Shader surfShader = Shader.Find(FC26PitchController.PitchShaderName);
                string matPath = MaterialsFolder + "/M_FC26_PitchSurface.mat";
                Material surfMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (surfMat == null)
                {
                    surfMat = new Material(surfShader) { name = "M_FC26_PitchSurface" };
                    AssetDatabase.CreateAsset(surfMat, matPath);
                }
                else
                {
                    surfMat.shader = surfShader;
                    EditorUtility.SetDirty(surfMat);
                }

                string physPath = MaterialsFolder + "/PM_FC26_StadiumTurf.physicMaterial";
                PhysicMaterial physMat = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(physPath);
                if (physMat == null)
                {
                    physMat = new PhysicMaterial("PM_FC26_StadiumTurf")
                    {
                        bounciness = 0.34f,
                        dynamicFriction = 0.44f,
                        staticFriction = 0.48f,
                        frictionCombine = PhysicMaterialCombine.Average,
                        bounceCombine = PhysicMaterialCombine.Average
                    };
                    AssetDatabase.CreateAsset(physMat, physPath);
                }

                ctrl.AssignSavedGroundAssets(savedMesh, surfMat, physMat);
            }
            else
            {
                ctrl.RebuildPitchGround(forceRebuildMesh: true);
                ctrl.SyncAllMaterialProperties();
            }

            return pitchGo;
        }

        public static void BuildFC26StadiumDemoScene(
            FC26GrassQualityPreset quality = FC26GrassQualityPreset.High_FC26Match,
            FC26MowingPattern mowing = FC26MowingPattern.ClassicTransverseStripes,
            FC26TurfColorTheme theme = FC26TurfColorTheme.FC26_EuropeanDaylight,
            Mesh customMesh = null,
            Texture2D customBladeTex = null,
            Texture2D customGroundTex = null)
        {
            EnsureFolder("Assets/FC26PitchTurfPro/Demo/Scenes");
            EnsureFolder(PrefabsFolder);

            FC26PitchControllerEditor.FixAndSaveUrpShadowAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Configure crisp outdoor stadium ambient lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.68f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.42f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.22f, 0.12f, 1f);

            // 1. Stadium Sun Directional Light (Angled at 36 deg elevation so goalpost, net, flag & ball cast rich long shadows onto grass!)
            var sunGo = new GameObject("Directional Light_StadiumSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.965f, 0.90f, 1f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.3f;
            sunGo.transform.rotation = Quaternion.Euler(36f, -42f, 0f);
            TryAddUrpLightData(sunGo);

            // 2. Build & Save FC26 Pitch + Prefab
            GameObject pitchGo = CreateConfiguredPitchObject(
                "FC26_StadiumPitch_11v11",
                Vector3.zero,
                quality,
                mowing,
                theme,
                saveAssets: true,
                customMesh,
                customBladeTex,
                customGroundTex);

            string pitchPrefabPath = PrefabsFolder + "/P_FC26_FIFA11v11_Pitch.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(pitchGo, pitchPrefabPath, InteractionMode.AutomatedAction);

            var pitchCtrl = pitchGo.GetComponent<FC26PitchController>();

            // 3. Spawn North & South FIFA 11v11 Goals, Corner Flags, Match Soccer Ball & Shot Controller
            Transform ballTransform = SpawnStadiumGoalsAndCornerFlags(pitchGo.transform, pitchCtrl.pitchWidth, pitchCtrl.pitchLength, spawnShooterAndBall: true, out Transform northGoalTransform);

            // 4. Main Camera positioned at FC26 Penalty / Free-Kick Hero Angle showing 3D grass, mowing stripes, chalk lines & goal shadows!
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 650f;
            camGo.AddComponent<AudioListener>();
            TryAddUrpCameraData(camGo);

            if (northGoalTransform != null)
            {
                var rtCam = camGo.AddComponent<RuntimeCameraController>();
                rtCam.targetGoalTransform = northGoalTransform;
                rtCam.minGroundHeight = 0.06f;
                rtCam.SetBookmarkView(new Vector3(-2.1f, 1.45f, -13.8f), new Vector3(0f, 0.85f, 0.5f));

                var shooter = FindObjectOfType<SoccerShotController>();
                if (shooter != null) shooter.viewCamera = cam;
            }

            var showcase = camGo.AddComponent<FC26StadiumCameraShowcase>();
            showcase.pitchController = pitchCtrl;
            showcase.soccerBallTransform = ballTransform;

            EditorSceneManager.SaveScene(scene, DemoScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SceneView.RepaintAll();

            Debug.Log("[FC26PitchTurfPro] Built & opened FC26 Stadium Pitch Demo Scene at: " + DemoScenePath);
        }

        private static Transform SpawnStadiumGoalsAndCornerFlags(
            Transform pitchTransform,
            float pitchWidth,
            float pitchLength,
            bool spawnShooterAndBall)
        {
            return SpawnStadiumGoalsAndCornerFlags(pitchTransform, pitchWidth, pitchLength, spawnShooterAndBall, out _);
        }

        private static Transform SpawnStadiumGoalsAndCornerFlags(
            Transform pitchTransform,
            float pitchWidth,
            float pitchLength,
            bool spawnShooterAndBall,
            out Transform northGoalOut)
        {
            northGoalOut = null;
            float halfL = pitchLength * 0.5f;
            float halfW = pitchWidth * 0.5f;

            var fixturesRoot = new GameObject("StadiumFixtures_GoalsAndFlags");
            fixturesRoot.transform.position = pitchTransform.position;
            fixturesRoot.transform.rotation = pitchTransform.rotation;

            // North Goal (at +52.5m Z, net extending into +Z)
            GameObject northGoal = GoalNetSetupWizardWindow.CreateConfiguredGoalObject(
                "Goal_North_FIFA11v11",
                GoalSizePreset.FIFA_11v11,
                GoalNetStylePreset.FC26Plush,
                RearSupportStyle.StadiumStanchionCable,
                null);
            northGoal.transform.SetParent(fixturesRoot.transform, false);
            northGoal.transform.localPosition = new Vector3(0f, 0f, halfL);
            northGoal.transform.localRotation = Quaternion.identity;
            northGoalOut = northGoal.transform;

            // South Goal (at -52.5m Z, rotated 180 deg so net extends into -Z)
            GameObject southGoal = GoalNetSetupWizardWindow.CreateConfiguredGoalObject(
                "Goal_South_FIFA11v11",
                GoalSizePreset.FIFA_11v11,
                GoalNetStylePreset.FC26Plush,
                RearSupportStyle.StadiumStanchionCable,
                null);
            southGoal.transform.SetParent(fixturesRoot.transform, false);
            southGoal.transform.localPosition = new Vector3(0f, 0f, -halfL);
            southGoal.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // 4 FIFA Corner Flags (1.5m tall poles casting crisp shadows onto corner grass!)
            Material poleMat = GetOrCreateSimpleLitMaterial(MaterialsFolder + "/M_FC26_CornerPole.mat", new Color(0.95f, 0.96f, 0.96f, 1f));
            Material flagMat = GetOrCreateSimpleLitMaterial(MaterialsFolder + "/M_FC26_CornerFlag.mat", new Color(0.95f, 0.28f, 0.12f, 1f));

            CreateCornerFlag(fixturesRoot.transform, "CornerFlag_NE", new Vector3(halfW, 0f, halfL), poleMat, flagMat);
            CreateCornerFlag(fixturesRoot.transform, "CornerFlag_NW", new Vector3(-halfW, 0f, halfL), poleMat, flagMat);
            CreateCornerFlag(fixturesRoot.transform, "CornerFlag_SE", new Vector3(halfW, 0f, -halfL), poleMat, flagMat);
            CreateCornerFlag(fixturesRoot.transform, "CornerFlag_SW", new Vector3(-halfW, 0f, -halfL), poleMat, flagMat);

            Transform ballTr = null;
            if (spawnShooterAndBall)
            {
                Vector3 penSpotWorld = pitchTransform.TransformPoint(new Vector3(0.55f, 0.11f, halfL - 10.6f));
                GameObject ball = GoalNetSetupWizardWindow.CreateConfiguredSoccerBallObject("SoccerBall_Match", penSpotWorld, null);
                ballTr = ball.transform;

                var northSim = northGoal.GetComponent<GoalNetSimulation>();
                var ballRb = ball.GetComponent<Rigidbody>();
                if (northSim != null) northSim.ballRigidbody = ballRb;

                var pitchCtrl = pitchTransform.GetComponent<FC26PitchController>();
                if (pitchCtrl != null && !pitchCtrl.customTrampleTargets.Contains(ballTr))
                {
                    pitchCtrl.customTrampleTargets.Add(ballTr);
                }

                var shotGo = new GameObject("SoccerShotController");
                var shooter = shotGo.AddComponent<SoccerShotController>();
                shooter.netSim = northSim;
                shooter.netVisual = northGoal.GetComponent<GoalNetVisualController>();
                shooter.ballRb = ballRb;
                shooter.ballVisual = ball.GetComponent<SoccerBallVisualController>();
                shooter.ballTrail = ball.GetComponent<SoccerBallTrailController>();
            }

            return ballTr;
        }

        private static void CreateCornerFlag(Transform parent, string name, Vector3 localPos, Material poleMat, Material flagMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            pole.transform.localScale = new Vector3(0.032f, 0.75f, 0.032f);
            DestroyImmediate(pole.GetComponent<Collider>());
            var poleMr = pole.GetComponent<MeshRenderer>();
            poleMr.sharedMaterial = poleMat;
            poleMr.shadowCastingMode = ShadowCastingMode.On;

            var cloth = GameObject.CreatePrimitive(PrimitiveType.Quad);
            cloth.name = "Flag";
            cloth.transform.SetParent(root.transform, false);
            cloth.transform.localPosition = new Vector3(0.18f, 1.35f, 0f);
            cloth.transform.localScale = new Vector3(0.36f, 0.26f, 1f);
            DestroyImmediate(cloth.GetComponent<Collider>());
            var flagMr = cloth.GetComponent<MeshRenderer>();
            flagMr.sharedMaterial = flagMat;
            flagMr.shadowCastingMode = ShadowCastingMode.TwoSided;
        }

        private static Material GetOrCreateSimpleLitMaterial(string matAssetPath, Color baseColor)
        {
            EnsureFolder(MaterialsFolder);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(litShader) { name = Path.GetFileNameWithoutExtension(matAssetPath) };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                mat.color = baseColor;
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                mat.color = baseColor;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetFolderPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
                AssetDatabase.Refresh();
            }
        }

        private static void SaveOrReplaceAsset(UnityEngine.Object asset, string path)
        {
            UnityEngine.Object existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
            if (existing != null)
            {
                if (existing is Mesh existingMesh && asset is Mesh newMesh)
                {
                    existingMesh.Clear();
                    EditorUtility.CopySerialized(newMesh, existingMesh);
                    DestroyImmediate(newMesh);
                    EditorUtility.SetDirty(existingMesh);
                    return;
                }
                EditorUtility.CopySerialized(asset, existing);
                DestroyImmediate(asset);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(asset, path);
            }
        }

        private static void TryAddUrpLightData(GameObject go)
        {
            Type t = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
            if (t != null && go.GetComponent(t) == null) go.AddComponent(t);
        }

        private static void TryAddUrpCameraData(GameObject go)
        {
            Type t = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (t != null && go.GetComponent(t) == null) go.AddComponent(t);
        }
    }
}
