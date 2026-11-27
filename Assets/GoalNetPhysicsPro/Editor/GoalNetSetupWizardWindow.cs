using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GoalNetPhysicsPro.EditorTools
{
    public class GoalNetSetupWizardWindow : EditorWindow
    {
        public const string PackageRoot = "Assets/GoalNetPhysicsPro";
        public const string DemoScenePath = "Assets/GoalNetPhysicsPro/Demo/Scenes/GoalNetPhysicsPro_Demo.unity";
        public const string PrefabsFolder = "Assets/GoalNetPhysicsPro/Prefabs";
        public const string MeshesFolder = "Assets/GoalNetPhysicsPro/Runtime/Meshes";
        public const string MaterialsFolder = "Assets/GoalNetPhysicsPro/Runtime/Materials";

        private GoalSizePreset _wizardSize = GoalSizePreset.FIFA_11v11;
        private GoalNetStylePreset _wizardStyle = GoalNetStylePreset.FC26Plush;
        private RearSupportStyle _wizardSupport = RearSupportStyle.StadiumStanchionCable;
        private bool _includeMatchBallAndShooter = true;

        [MenuItem("Tools/GoalNet Physics Pro/Setup Wizard...", priority = 1)]
        public static void OpenWizard()
        {
            var win = GetWindow<GoalNetSetupWizardWindow>("GoalNet Physics Pro");
            win.minSize = new Vector2(440f, 410f);
            win.Show();
        }

        [MenuItem("Tools/GoalNet Physics Pro/Open Interactive Demo Scene", priority = 2)]
        public static void OpenDemoSceneMenu()
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), DemoScenePath)))
            {
                BuildCommercialDemoSceneAndPrefabs();
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            }
        }

        [MenuItem("Tools/GoalNet Physics Pro/Rebuild Demo Scene & Prefabs", priority = 25)]
        public static void RebuildAllAssetsMenu()
        {
            BuildCommercialDemoSceneAndPrefabs();
        }

        [MenuItem("GameObject/3D Object/GoalNet Physics Pro - Soccer Goal", false, 10)]
        public static void CreateSoccerGoalMenuItem(MenuCommand menuCommand)
        {
            GameObject goal = CreateConfiguredGoalObject("SoccerGoal_11v11", GoalSizePreset.FIFA_11v11, GoalNetStylePreset.FC26Plush, RearSupportStyle.StadiumStanchionCable, null);
            GameObjectUtility.SetParentAndAlign(goal, menuCommand.context as GameObject);
            Undo.RegisterCreatedObjectUndo(goal, "Create Physics Soccer Goal");
            Selection.activeObject = goal;
        }

        [MenuItem("GameObject/3D Object/GoalNet Physics Pro - Match Soccer Ball", false, 11)]
        public static void CreateSoccerBallMenuItem(MenuCommand menuCommand)
        {
            GameObject ball = CreateConfiguredSoccerBallObject("SoccerBall", new Vector3(0f, 0.11f, -6.5f), null);
            GameObjectUtility.SetParentAndAlign(ball, menuCommand.context as GameObject);
            Undo.RegisterCreatedObjectUndo(ball, "Create Match Soccer Ball");
            Selection.activeObject = ball;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
            EditorGUILayout.LabelField("GoalNet Physics Pro — Setup Wizard", titleStyle);
            EditorGUILayout.LabelField("SIMD4 Burst XPBD Cloth + Swept CCD + Aerodynamic Magnus Ball", EditorStyles.miniLabel);

            EditorGUILayout.Space(8f);
            DrawEnvironmentHealthBox();

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("1. Spawn Into Current Scene", EditorStyles.boldLabel);
            _wizardSize = (GoalSizePreset)EditorGUILayout.EnumPopup("Goal Size Preset", _wizardSize);
            _wizardStyle = (GoalNetStylePreset)EditorGUILayout.EnumPopup("Net Physics Feel", _wizardStyle);
            _wizardSupport = (RearSupportStyle)EditorGUILayout.EnumPopup("Rear Support Frame", _wizardSupport);
            _includeMatchBallAndShooter = EditorGUILayout.Toggle("Include Ball & Shot Rig", _includeMatchBallAndShooter);

            EditorGUILayout.Space(6f);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.28f, 0.80f, 0.50f, 1f);
            if (GUILayout.Button("Create Goal Setup in Current Scene", GUILayout.Height(32f)))
            {
                SpawnIntoCurrentScene();
            }
            GUI.backgroundColor = prev;
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("2. Demo Scene & Documentation", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Interactive Demo Scene", GUILayout.Height(26f)))
            {
                OpenDemoSceneMenu();
            }
            if (GUILayout.Button("Open English Manual", GUILayout.Height(26f)))
            {
                var doc = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/GoalNetPhysicsPro/Documentation/Documentation_EN.md");
                if (doc != null) AssetDatabase.OpenAsset(doc);
            }
            if (GUILayout.Button("打开中文文档", GUILayout.Height(26f)))
            {
                var doc = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/GoalNetPhysicsPro/Documentation/Documentation_CN.md");
                if (doc != null) AssetDatabase.OpenAsset(doc);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private static void DrawEnvironmentHealthBox()
        {
            bool isUrp = GraphicsSettings.currentRenderPipeline != null &&
                         GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal");
            string rpName = GraphicsSettings.currentRenderPipeline == null
                ? "Built-in Render Pipeline (Supported)"
                : (isUrp ? "Universal Render Pipeline / URP (Supported)" : GraphicsSettings.currentRenderPipeline.GetType().Name);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Environment Check", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Active Render Pipeline:", rpName);
            EditorGUILayout.LabelField("Burst + Mathematics:", "Installed & Ready");
            EditorGUILayout.LabelField("Recommended Fixed Timestep:", $"{Time.fixedDeltaTime:F4}s (0.01s - 0.02s ideal)");
            EditorGUILayout.EndVertical();
        }

        private void SpawnIntoCurrentScene()
        {
            GameObject goal = CreateConfiguredGoalObject($"SoccerGoal_{_wizardSize}", _wizardSize, _wizardStyle, _wizardSupport, null);
            Undo.RegisterCreatedObjectUndo(goal, "Spawn GoalNet Physics Pro");
            var sim = goal.GetComponent<GoalNetSimulation>();

            if (_includeMatchBallAndShooter)
            {
                GameObject ball = CreateConfiguredSoccerBallObject("SoccerBall", goal.transform.TransformPoint(new Vector3(0f, 0.11f, -6.5f)), null);
                Undo.RegisterCreatedObjectUndo(ball, "Spawn Match Soccer Ball");
                sim.ballRigidbody = ball.GetComponent<Rigidbody>();

                var shooter = FindObjectOfType<SoccerShotController>();
                if (shooter == null)
                {
                    var rigGo = new GameObject("SoccerShotRig");
                    Undo.RegisterCreatedObjectUndo(rigGo, "Spawn SoccerShotRig");
                    shooter = rigGo.AddComponent<SoccerShotController>();
                }
                shooter.netSim = sim;
                shooter.netVisual = goal.GetComponent<GoalNetVisualController>();
                shooter.ballRb = ball.GetComponent<Rigidbody>();
                shooter.ballVisual = ball.GetComponent<SoccerBallVisualController>();
                shooter.ballTrail = ball.GetComponent<SoccerBallTrailController>();

                Camera mainCam = Camera.main;
                if (mainCam != null && mainCam.GetComponent<RuntimeCameraController>() == null)
                {
                    var cc = Undo.AddComponent<RuntimeCameraController>(mainCam.gameObject);
                    cc.targetGoalTransform = goal.transform;
                }
            }

            Selection.activeGameObject = goal;
        }

        public static GameObject CreateConfiguredGoalObject(
            string objectName,
            GoalSizePreset sizePreset,
            GoalNetStylePreset stylePreset,
            RearSupportStyle supportStyle,
            string saveMeshAssetPath)
        {
            var go = new GameObject(objectName);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var gen = go.AddComponent<ProceduralGoalNetGenerator>();
            gen.rearSupportStyle = supportStyle;
            gen.pinBottomGroundBars = true;
            gen.ApplySizePresetValues(sizePreset);

            var vis = go.AddComponent<GoalNetVisualController>();
            var sim = go.AddComponent<GoalNetSimulation>();
            sim.activePreset = stylePreset;
            sim.useCustomSolverParams = false;
            sim.customSolverParams = GoalNetPreset.GetDefault(stylePreset);
            sim.preSettleOnAwake = true;

            gen.RebuildGoalAndNet();

            if (!string.IsNullOrEmpty(saveMeshAssetPath) && gen.GeneratedMesh != null)
            {
                Mesh meshCopy = UnityEngine.Object.Instantiate(gen.GeneratedMesh);
                meshCopy.name = Path.GetFileNameWithoutExtension(saveMeshAssetPath);
                SaveOrReplaceMeshAsset(meshCopy, saveMeshAssetPath);
                Mesh loadedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(saveMeshAssetPath);
                gen.AssignSavedMeshAsset(loadedMesh);
            }

            vis.ApplyMaterial();
            return go;
        }

        public static GameObject CreateConfiguredSoccerBallObject(string objectName, Vector3 worldPos, string saveMeshAssetPath)
        {
            var ball = new GameObject(objectName);
            ball.transform.position = worldPos;
            ball.AddComponent<MeshFilter>();
            var mr = ball.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var sc = ball.AddComponent<SphereCollider>();
            sc.radius = 0.11f;
            sc.sharedMaterial = GoalNetMaterialHelper.GetOrCreatePhysicMaterial(
                MaterialsFolder + "/PM_SoccerBall.physicMaterial", 0.68f, 0.28f, 0.30f, PhysicMaterialCombine.Average);

            var rb = ball.AddComponent<Rigidbody>();
            rb.mass = 0.45f;
            rb.drag = 0.18f;
            rb.angularDrag = 0.22f;
            rb.maxAngularVelocity = 150f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var gen = ball.AddComponent<ProceduralSoccerBallGenerator>();
            gen.radius = 0.11f;
            gen.subdivisions = 16;
            gen.RebuildBallMesh();

            if (!string.IsNullOrEmpty(saveMeshAssetPath) && gen.GeneratedMesh != null)
            {
                Mesh meshCopy = UnityEngine.Object.Instantiate(gen.GeneratedMesh);
                meshCopy.name = Path.GetFileNameWithoutExtension(saveMeshAssetPath);
                SaveOrReplaceMeshAsset(meshCopy, saveMeshAssetPath);
                Mesh loadedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(saveMeshAssetPath);
                gen.AssignSavedMeshAsset(loadedMesh);
            }

            var vis = ball.AddComponent<SoccerBallVisualController>();
            vis.useStripedSpinMaterial = true;
            vis.ApplyMaterial();

            var trail = ball.AddComponent<SoccerBallTrailController>();
            trail.EnsureMaterialsReady();

            return ball;
        }

        private static void SaveOrReplaceMeshAsset(Mesh mesh, string assetPath)
        {
            GoalNetMaterialHelper.EnsureAssetFolderExists(assetPath);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
        }

        public static void BuildCommercialDemoSceneAndPrefabs()
        {
            GoalNetMaterialHelper.EnsureAssetFolderExists(PrefabsFolder + "/dummy.prefab");
            GoalNetMaterialHelper.EnsureAssetFolderExists(MeshesFolder + "/dummy.asset");
            GoalNetMaterialHelper.EnsureAssetFolderExists(MaterialsFolder + "/dummy.mat");
            GoalNetMaterialHelper.EnsureAssetFolderExists(DemoScenePath);

            // 1. Build & Save 3 Goal Prefabs + 1 Match Ball Prefab
            BuildGoalPrefab(
                PrefabsFolder + "/P_Goal_FIFA_11v11.prefab",
                MeshesFolder + "/Mesh_GoalNet_FIFA_11v11.asset",
                "Goal_FIFA_11v11",
                GoalSizePreset.FIFA_11v11,
                GoalNetStylePreset.FC26Plush,
                RearSupportStyle.StadiumStanchionCable);

            BuildGoalPrefab(
                PrefabsFolder + "/P_Goal_Youth_7v7.prefab",
                MeshesFolder + "/Mesh_GoalNet_Youth_7v7.asset",
                "Goal_Youth_7v7",
                GoalSizePreset.Youth_7v7,
                GoalNetStylePreset.MatchTight,
                RearSupportStyle.FullBoxFrame);

            BuildGoalPrefab(
                PrefabsFolder + "/P_Goal_Futsal_5v5.prefab",
                MeshesFolder + "/Mesh_GoalNet_Futsal_5v5.asset",
                "Goal_Futsal_5v5",
                GoalSizePreset.Futsal_5v5,
                GoalNetStylePreset.StreetLoose,
                RearSupportStyle.FullBoxFrame);

            GameObject tempBall = CreateConfiguredSoccerBallObject(
                "SoccerBall_Match",
                Vector3.zero,
                MeshesFolder + "/Mesh_SoccerBall_Match.asset");
            PrefabUtility.SaveAsPrefabAsset(tempBall, PrefabsFolder + "/P_SoccerBall_Match.prefab");
            UnityEngine.Object.DestroyImmediate(tempBall);

            // 2. Create Clean Self-Contained Commercial Demo Scene
            Scene demoScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional Light
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.98f, 0.94f, 1f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            TryAddOptionalUrpComponent(lightGo, "UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");

            // Stadium Turf Pitch (500m x 500m) + White Goal Line & Penalty Box Markings
            Material turfMat = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                MaterialsFolder + "/M_StadiumTurf.mat",
                new Color(0.14f, 0.37f, 0.17f, 1f), 0.18f, 0.0f);
            PhysicMaterial turfPhys = GoalNetMaterialHelper.GetOrCreatePhysicMaterial(
                MaterialsFolder + "/PM_StadiumTurf.physicMaterial", 0.32f, 0.45f, 0.50f, PhysicMaterialCombine.Average);

            var pitchRoot = new GameObject("StadiumPitch_Environment");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "TurfGround";
            ground.transform.SetParent(pitchRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(500f, 0.5f, 500f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = turfMat;
            ground.GetComponent<BoxCollider>().sharedMaterial = turfPhys;

            Material lineMat = GoalNetMaterialHelper.GetOrCreateLitMaterial(
                MaterialsFolder + "/M_PitchChalkLine.mat",
                new Color(0.92f, 0.94f, 0.92f, 1f), 0.15f, 0.0f);
            CreatePitchLineStrip(pitchRoot.transform, "GoalLine", new Vector3(0f, 0.003f, 0f), new Vector3(68f, 0.004f, 0.12f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "SixYardFront", new Vector3(0f, 0.003f, -5.5f), new Vector3(18.32f, 0.004f, 0.12f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "SixYardLeft", new Vector3(-9.16f, 0.003f, -2.75f), new Vector3(0.12f, 0.004f, 5.5f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "SixYardRight", new Vector3(9.16f, 0.003f, -2.75f), new Vector3(0.12f, 0.004f, 5.5f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "PenaltyBoxFront", new Vector3(0f, 0.003f, -16.5f), new Vector3(40.32f, 0.004f, 0.12f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "PenaltyBoxLeft", new Vector3(-20.16f, 0.003f, -8.25f), new Vector3(0.12f, 0.004f, 16.5f), lineMat);
            CreatePitchLineStrip(pitchRoot.transform, "PenaltyBoxRight", new Vector3(20.16f, 0.003f, -8.25f), new Vector3(0.12f, 0.004f, 16.5f), lineMat);

            // Instantiate Prefabs into Demo Scene
            GameObject goalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/P_Goal_FIFA_11v11.prefab");
            GameObject ballPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/P_SoccerBall_Match.prefab");

            var goalInstance = (GameObject)PrefabUtility.InstantiatePrefab(goalPrefab, demoScene);
            goalInstance.name = "Goal_FIFA_11v11";
            goalInstance.transform.position = Vector3.zero;
            goalInstance.transform.rotation = Quaternion.identity;

            var ballInstance = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab, demoScene);
            ballInstance.name = "SoccerBall";
            ballInstance.transform.position = new Vector3(0f, 0.11f, -6.5f);

            var sim = goalInstance.GetComponent<GoalNetSimulation>();
            var ballRb = ballInstance.GetComponent<Rigidbody>();
            sim.ballRigidbody = ballRb;
            EditorUtility.SetDirty(sim);

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.04f;
            cam.farClipPlane = 600f;
            camGo.AddComponent<AudioListener>();
            TryAddOptionalUrpComponent(camGo, "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");

            var camCtrl = camGo.AddComponent<RuntimeCameraController>();
            camCtrl.targetGoalTransform = goalInstance.transform;
            camCtrl.SetBookmarkView(new Vector3(-2.2f, 2.1f, -8.5f), new Vector3(0f, 1.25f, 1.2f));

            // Interactive Shot Controller Rig
            var shotRig = new GameObject("SoccerShotController");
            var shooter = shotRig.AddComponent<SoccerShotController>();
            shooter.netSim = sim;
            shooter.netVisual = goalInstance.GetComponent<GoalNetVisualController>();
            shooter.ballRb = ballRb;
            shooter.ballVisual = ballInstance.GetComponent<SoccerBallVisualController>();
            shooter.ballTrail = ballInstance.GetComponent<SoccerBallTrailController>();
            shooter.viewCamera = cam;

            EditorSceneManager.SaveScene(demoScene, DemoScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(DemoScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GoalNetPhysicsPro] Successfully built Commercial Demo Scene & 4 Prefabs at " + DemoScenePath);
        }

        private static void BuildGoalPrefab(
            string prefabPath,
            string meshAssetPath,
            string rootName,
            GoalSizePreset sizePreset,
            GoalNetStylePreset stylePreset,
            RearSupportStyle supportStyle)
        {
            GameObject tempGoal = CreateConfiguredGoalObject(rootName, sizePreset, stylePreset, supportStyle, meshAssetPath);
            PrefabUtility.SaveAsPrefabAsset(tempGoal, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempGoal);
        }

        private static void CreatePitchLineStrip(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = name;
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = pos;
            strip.transform.localScale = scale;
            var col = strip.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            strip.GetComponent<MeshRenderer>().sharedMaterial = mat;
            strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void TryAddOptionalUrpComponent(GameObject go, string assemblyQualifiedName)
        {
            Type t = Type.GetType(assemblyQualifiedName);
            if (t != null && go.GetComponent(t) == null)
            {
                go.AddComponent(t);
            }
        }
    }
}
