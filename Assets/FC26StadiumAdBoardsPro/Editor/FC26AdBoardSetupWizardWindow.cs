using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FC26StadiumAdBoardsPro.EditorTools
{
    public class FC26AdBoardSetupWizardWindow : EditorWindow
    {
        public const string PackageRoot = "Assets/FC26StadiumAdBoardsPro";
        public const string DemoScenePath = "Assets/FC26StadiumAdBoardsPro/Demo/Scenes/FC26_StadiumAdBoards_Demo.unity";
        public const string PrefabsFolder = "Assets/FC26StadiumAdBoardsPro/Prefabs";
        public const string MaterialsFolder = "Assets/FC26StadiumAdBoardsPro/Runtime/Materials";
        public const string MeshesFolder = "Assets/FC26StadiumAdBoardsPro/Runtime/Meshes";

        private FC26AdBoardPerimeterLayout _layout = FC26AdBoardPerimeterLayout.Full360StadiumLoop;
        private FC26LEDTransitionStyle _transition = FC26LEDTransitionStyle.AutoDirectorCycle;
        private FC26LEDPixelPitchPreset _pitchPreset = FC26LEDPixelPitchPreset.P8_StadiumStandard_112px;
        private Texture _customBannerOrVideo;
        private bool _includeRearSteelStruts = true;

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Setup Wizard...", priority = 1)]
        public static void OpenWizard()
        {
            var win = GetWindow<FC26AdBoardSetupWizardWindow>("FC26 LED AdBoards");
            win.minSize = new Vector2(460f, 410f);
            win.Show();
        }

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Add Perimeter LED Ad-Boards to Current Scene", priority = 2)]
        public static void AddToCurrentSceneMenu()
        {
            SpawnAdBoardsIntoCurrentScene();
        }

        [MenuItem("Tools/FC26 Stadium AdBoards Pro/Build & Open FC26 Stadium Ad-Boards Demo Scene", priority = 3)]
        public static void BuildAndOpenDemoMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildStadiumAdBoardsDemoScene();
        }

        [MenuItem("GameObject/3D Object/FC26 Stadium AdBoards Pro - Perimeter LED Ribbon", false, 13)]
        public static void CreateAdBoardMenuItem(MenuCommand cmd)
        {
            GameObject go = SpawnAdBoardsIntoCurrentScene();
            GameObjectUtility.SetParentAndAlign(go, cmd.context as GameObject);
            Selection.activeGameObject = go;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
            EditorGUILayout.LabelField("FC26 Stadium AdBoards Pro — 球场场边 LED 广告牌向导", titleStyle);
            EditorGUILayout.LabelField("模块化 3D 防撞护垫机柜 + 背部 A 字镀锌钢架 + 近景 RGB 灯珠矩阵 + 多品牌动态转场", EditorStyles.miniLabel);

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("1. 围挡布局与 LED 显示规格", EditorStyles.boldLabel);
            _layout = (FC26AdBoardPerimeterLayout)EditorGUILayout.EnumPopup("球场围挡布局 (Layout)", _layout);
            _transition = (FC26LEDTransitionStyle)EditorGUILayout.EnumPopup("广告轮播转场动画 (Wipe)", _transition);
            _pitchPreset = (FC26LEDPixelPitchPreset)EditorGUILayout.EnumPopup("LED 灯珠点间距 (Pitch)", _pitchPreset);
            _includeRearSteelStruts = EditorGUILayout.Toggle("生成背部 A 字钢架与配电盒", _includeRearSteelStruts);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("2. 自定义广告贴图或视频流（可选，留空自动使用内置6品牌动态节奏轮播图集）", EditorStyles.boldLabel);
            _customBannerOrVideo = (Texture)EditorGUILayout.ObjectField("自定义贴图 / RenderTexture", _customBannerOrVideo, typeof(Texture), false);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10f);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.22f, 0.76f, 0.46f, 1f);
            if (GUILayout.Button("在当前球场周围一键生成 3D LED 广告牌围挡", GUILayout.Height(34f)))
            {
                SpawnAdBoardsIntoCurrentScene(_layout, _transition, _pitchPreset, _includeRearSteelStruts, _customBannerOrVideo);
            }

            GUI.backgroundColor = new Color(0.26f, 0.60f, 0.94f, 1f);
            if (GUILayout.Button("一键生成并打开完整球场 LED 广告牌演示场景 (推荐预览)", GUILayout.Height(34f)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    BuildStadiumAdBoardsDemoScene(_layout, _transition, _pitchPreset, _includeRearSteelStruts, _customBannerOrVideo);
                }
            }
            GUI.backgroundColor = prev;
        }

        public static GameObject SpawnAdBoardsIntoCurrentScene(
            FC26AdBoardPerimeterLayout layout = FC26AdBoardPerimeterLayout.Full360StadiumLoop,
            FC26LEDTransitionStyle transition = FC26LEDTransitionStyle.AutoDirectorCycle,
            FC26LEDPixelPitchPreset pitchPreset = FC26LEDPixelPitchPreset.P8_StadiumStandard_112px,
            bool includeStruts = true,
            Texture customTex = null)
        {
            // Auto-align to existing FC26PitchController in scene if present (via reflection so zero hard assembly dependency!)
            Vector3 targetPos = Vector3.zero;
            Quaternion targetRot = Quaternion.identity;
            float pitchW = 68.0f;
            float pitchL = 105.0f;

            MonoBehaviour pitchComp = FindPitchControllerSoft(out float detectedW, out float detectedL);
            if (pitchComp != null)
            {
                targetPos = pitchComp.transform.position;
                targetRot = pitchComp.transform.rotation;
                pitchW = detectedW;
                pitchL = detectedL;
            }

            var existing = FindObjectOfType<FC26StadiumAdBoardController>();
            if (existing != null)
            {
                Undo.RecordObject(existing, "Update FC26 Stadium LED AdBoards");
                existing.transform.SetPositionAndRotation(targetPos, targetRot);
                existing.pitchWidth = pitchW;
                existing.pitchLength = pitchL;
                existing.perimeterLayout = layout;
                existing.transitionStyle = transition;
                existing.pixelPitchPreset = pitchPreset;
                existing.generateRearSteelStruts = includeStruts;
                if (customTex != null) existing.customSponsorBannerOrVideo = customTex;
                existing.RebuildPerimeterBoards(forceRebuildMesh: true);
                AttachCameraHelperIfNeeded(existing);
                Selection.activeGameObject = existing.gameObject;
                SceneView.RepaintAll();
                return existing.gameObject;
            }

            GameObject go = CreateConfiguredAdBoardObject(
                "FC26_StadiumPerimeter_LEDAdBoards",
                targetPos,
                targetRot,
                pitchW,
                pitchL,
                layout,
                transition,
                pitchPreset,
                includeStruts,
                saveAssets: false,
                customTex: customTex);

            Undo.RegisterCreatedObjectUndo(go, "Create FC26 Stadium LED AdBoards");
            AttachCameraHelperIfNeeded(go.GetComponent<FC26StadiumAdBoardController>());
            Selection.activeGameObject = go;
            SceneView.RepaintAll();
            return go;
        }

        public static GameObject CreateConfiguredAdBoardObject(
            string name,
            Vector3 position,
            Quaternion rotation,
            float pitchWidth,
            float pitchLength,
            FC26AdBoardPerimeterLayout layout,
            FC26LEDTransitionStyle transition,
            FC26LEDPixelPitchPreset pitchPreset,
            bool includeStruts,
            bool saveAssets,
            Texture customTex = null)
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(MeshesFolder);
            EnsureFolder(PrefabsFolder);

            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, rotation);

            var ctrl = root.AddComponent<FC26StadiumAdBoardController>();
            ctrl.pitchWidth = pitchWidth;
            ctrl.pitchLength = pitchLength;
            ctrl.perimeterLayout = layout;
            ctrl.transitionStyle = transition;
            ctrl.pixelPitchPreset = pitchPreset;
            ctrl.generateRearSteelStruts = includeStruts;
            ctrl.customSponsorBannerOrVideo = customTex;
            ctrl.TryAutoBindDefaultTextures();

            if (saveAssets)
            {
                Mesh perimMesh = ProceduralAdBoardMeshBuilder.BuildStadiumPerimeterMesh(
                    pitchWidth, pitchLength, ctrl.boardDimensions, layout, includeStruts);
                string perimMeshPath = MeshesFolder + "/Mesh_FC26_StadiumPerimeterAdBoards.asset";
                SaveOrReplaceAsset(perimMesh, perimMeshPath);
                Mesh savedPerimMesh = AssetDatabase.LoadAssetAtPath<Mesh>(perimMeshPath);

                // Also save a single 1.60m modular LED cabinet mesh & prefab for individual placement!
                Mesh singleCabMesh = ProceduralAdBoardMeshBuilder.BuildSingleCabinetMesh(ctrl.boardDimensions);
                string singleMeshPath = MeshesFolder + "/Mesh_FC26_SingleLEDCabinet_1m6.asset";
                SaveOrReplaceAsset(singleCabMesh, singleMeshPath);
                Mesh savedSingleMesh = AssetDatabase.LoadAssetAtPath<Mesh>(singleMeshPath);

                Material ledMat = GetOrCreateShaderMaterial(
                    MaterialsFolder + "/M_FC26_StadiumLEDDisplay.mat",
                    FC26StadiumAdBoardController.LEDShaderName,
                    "M_FC26_StadiumLEDDisplay");

                Material hwMat = GetOrCreateShaderMaterial(
                    MaterialsFolder + "/M_FC26_AdBoardHardwarePBR.mat",
                    FC26StadiumAdBoardController.HardwareShaderName,
                    "M_FC26_AdBoardHardwarePBR");

                string physPath = MaterialsFolder + "/PM_FC26_AdBoardBounce.physicMaterial";
                PhysicMaterial physMat = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(physPath);
                if (physMat == null)
                {
                    physMat = new PhysicMaterial("PM_FC26_AdBoardBounce")
                    {
                        bounciness = 0.62f,
                        dynamicFriction = 0.32f,
                        staticFriction = 0.36f,
                        bounceCombine = PhysicMaterialCombine.Maximum,
                        frictionCombine = PhysicMaterialCombine.Average
                    };
                    AssetDatabase.CreateAsset(physMat, physPath);
                }

                ctrl.AssignSavedAssets(savedPerimMesh, ledMat, hwMat, physMat);

                // Save Single 1.60m Cabinet Prefab
                if (savedSingleMesh != null)
                {
                    var singleGo = new GameObject("FC26_SingleLEDCabinet_1m6");
                    var mf = singleGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = savedSingleMesh;
                    var mr = singleGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = new[] { ledMat, hwMat };
                    var mc = singleGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = savedSingleMesh;
                    mc.sharedMaterial = physMat;

                    PrefabUtility.SaveAsPrefabAsset(singleGo, PrefabsFolder + "/P_FC26_SingleLEDCabinet_1m6.prefab");
                    DestroyImmediate(singleGo);
                }
            }
            else
            {
                ctrl.RebuildPerimeterBoards(forceRebuildMesh: true);
            }

            return root;
        }

        public static void BuildStadiumAdBoardsDemoScene(
            FC26AdBoardPerimeterLayout layout = FC26AdBoardPerimeterLayout.Full360StadiumLoop,
            FC26LEDTransitionStyle transition = FC26LEDTransitionStyle.AutoDirectorCycle,
            FC26LEDPixelPitchPreset pitchPreset = FC26LEDPixelPitchPreset.P8_StadiumStandard_112px,
            bool includeStruts = true,
            Texture customTex = null)
        {
            EnsureFolder("Assets/FC26StadiumAdBoardsPro/Demo/Scenes");
            EnsureFolder(PrefabsFolder);
            EnsureHighFidelityShadows();

            // If FC26PitchSetupWizardWindow is present in the project, invoke its builder first so we get
            // the full 3D grass pitch + North/South FIFA 11v11 goals + corner flags + match ball!
            bool builtViaPitchWizard = TryBuildBasePitchSceneSoft();

            Scene activeScene;
            if (!builtViaPitchWizard)
            {
                activeScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SetupStandaloneLightingAndFloor();
            }
            else
            {
                activeScene = SceneManager.GetActiveScene();
            }

            // Build & connect Perimeter LED Ad-Boards + Outer Athletic Track Surround
            float pitchW = 68.0f;
            float pitchL = 105.0f;
            Vector3 pitchPos = Vector3.zero;
            MonoBehaviour pitchCtrl = FindPitchControllerSoft(out float detW, out float detL);
            if (pitchCtrl != null)
            {
                pitchW = detW;
                pitchL = detL;
                pitchPos = pitchCtrl.transform.position;
            }

            CreateStadiumTrackSurround(pitchPos, pitchW, pitchL);

            GameObject boardsGo = CreateConfiguredAdBoardObject(
                "FC26_StadiumPerimeter_LEDAdBoards",
                pitchPos,
                Quaternion.identity,
                pitchW,
                pitchL,
                layout,
                transition,
                pitchPreset,
                includeStruts,
                saveAssets: true,
                customTex: customTex);

            string perimPrefabPath = PrefabsFolder + "/P_FC26_StadiumPerimeterAdBoards.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(boardsGo, perimPrefabPath, InteractionMode.AutomatedAction);

            var boardsCtrl = boardsGo.GetComponent<FC26StadiumAdBoardController>();
            AttachCameraHelperIfNeeded(boardsCtrl);

            // Position Main Camera at an angled corner/goal hero view showcasing both 3D grass, goal net & glowing LED boards!
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                float bx = pitchW * 0.5f + boardsCtrl.boardDimensions.touchlineOffsetFromLine;
                float bz = pitchL * 0.5f + boardsCtrl.boardDimensions.goalLineOffsetFromLine;
                mainCam.transform.position = pitchPos + new Vector3(-12.5f, 2.35f, pitchL * 0.5f - 18.5f);
                mainCam.transform.LookAt(pitchPos + new Vector3(6.5f, 0.65f, bz - 1.5f));
            }

            EditorSceneManager.SaveScene(activeScene, DemoScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SceneView.RepaintAll();
            Debug.Log("[FC26StadiumAdBoardsPro] Built & opened Stadium LED Ad-Boards Demo Scene at: " + DemoScenePath);
        }

        private static void CreateStadiumTrackSurround(Vector3 center, float pitchW, float pitchL)
        {
            if (GameObject.Find("StadiumTrack_OuterSurround") != null) return;

            var root = new GameObject("StadiumTrack_OuterSurround");
            root.transform.position = center;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            Material trackMat = GetOrCreateShaderMaterial(
                MaterialsFolder + "/M_FC26_AthleticTrack.mat",
                lit != null ? lit.name : "Universal Render Pipeline/Lit",
                "M_FC26_AthleticTrack");
            if (trackMat.HasProperty("_BaseColor")) trackMat.SetColor("_BaseColor", new Color(0.46f, 0.29f, 0.25f, 1f));
            if (trackMat.HasProperty("_Smoothness")) trackMat.SetFloat("_Smoothness", 0.16f);
            trackMat.color = new Color(0.46f, 0.29f, 0.25f, 1f);
            EditorUtility.SetDirty(trackMat);

            var plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plane.name = "AthleticTrack_Floor";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            plane.transform.localScale = new Vector3(pitchW + 96f, 0.12f, pitchL + 96f);
            DestroyImmediate(plane.GetComponent<Collider>());
            var mr = plane.GetComponent<MeshRenderer>();
            mr.sharedMaterial = trackMat;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static bool TryBuildBasePitchSceneSoft()
        {
            Type wizardType = Type.GetType("FC26PitchTurfPro.EditorTools.FC26PitchSetupWizardWindow, FC26PitchTurfPro.Editor");
            if (wizardType == null) return false;

            MethodInfo mi = wizardType.GetMethod("BuildFC26StadiumDemoScene", BindingFlags.Public | BindingFlags.Static);
            if (mi == null) return false;

            ParameterInfo[] pars = mi.GetParameters();
            object[] args = new object[pars.Length];
            for (int i = 0; i < pars.Length; i++)
            {
                args[i] = pars[i].HasDefaultValue ? pars[i].DefaultValue : null;
            }
            mi.Invoke(null, args);
            return true;
        }

        private static MonoBehaviour FindPitchControllerSoft(out float pitchW, out float pitchL)
        {
            pitchW = 68.0f;
            pitchL = 105.0f;
            Type pitchType = Type.GetType("FC26PitchTurfPro.FC26PitchController, FC26PitchTurfPro.Runtime");
            if (pitchType == null) return null;

            var found = FindObjectOfType(pitchType) as MonoBehaviour;
            if (found != null)
            {
                FieldInfo fw = pitchType.GetField("pitchWidth", BindingFlags.Public | BindingFlags.Instance);
                FieldInfo fl = pitchType.GetField("pitchLength", BindingFlags.Public | BindingFlags.Instance);
                if (fw != null) pitchW = (float)fw.GetValue(found);
                if (fl != null) pitchL = (float)fl.GetValue(found);
            }
            return found;
        }

        private static void SetupStandaloneLightingAndFloor()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.68f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.42f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.22f, 0.12f, 1f);

            var sunGo = new GameObject("Directional Light_StadiumSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.965f, 0.90f, 1f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(36f, -42f, 0f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.03f;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderShadows = true;
        }

        private static void AttachCameraHelperIfNeeded(FC26StadiumAdBoardController ctrl)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;
            var helper = mainCam.GetComponent<FC26AdBoardCameraShowcase>();
            if (helper == null) helper = mainCam.gameObject.AddComponent<FC26AdBoardCameraShowcase>();
            helper.adBoardController = ctrl;
        }

        private static void EnsureHighFidelityShadows()
        {
            UniversalRenderPipelineAsset hiUrp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                "Assets/Settings/URP-HighFidelity.asset");
            if (hiUrp != null)
            {
                hiUrp.shadowDistance = Mathf.Max(hiUrp.shadowDistance, 95f);
                hiUrp.shadowCascadeCount = 4;
                EditorUtility.SetDirty(hiUrp);
            }
        }

        private static Material GetOrCreateShaderMaterial(string assetPath, string shaderName, string matName)
        {
            EnsureFolder(MaterialsFolder);
            Shader sh = Shader.Find(shaderName);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(sh) { name = matName };
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = sh;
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
    }
}
