using UnityEngine;
using UnityEngine.Rendering;

namespace FC26StadiumAdBoardsPro
{
    /// <summary>
    /// Master controller for EA Sports FC 26 / FIFA Broadcast Perimeter LED Advertising Boards.
    /// Generates modular 3D LED cabinets with rounded player-safety top cushions, sun louvers,
    /// rear galvanized steel A-frame struts, and drives user-controllable slow horizontal flow,
    /// optional stationary holds, and multi-mode louver / drum-roll broadcast transitions.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FC26StadiumAdBoardController : MonoBehaviour
    {
        public const string MeshChildName = "PerimeterAdBoards_Geometry";
        public const string LEDShaderName = "FC26StadiumAdBoardsPro/FC26StadiumLEDDisplay";
        public const string HardwareShaderName = "FC26StadiumAdBoardsPro/FC26AdBoardHardwarePBR";

        // =====================================================================
        // 1. Custom Sponsor Banner / Video & Custom Mesh Slots
        // =====================================================================
        [Header("1. Sponsor Atlas, Video Texture & Custom Cabinet Slots")]
        [Tooltip("内置6行无缝球场LED广告图集（含Alpha动态流光箭头与标题扫光遮罩：蓝/红/黑绿/钛白/祖母绿/活力橙六大品牌）。")]
        public Texture2D defaultSponsorAtlas;

        [Tooltip("可选：拖入自定义单张广告贴图或 VideoPlayer 渲染输出的 RenderTexture！留空则使用内置6品牌轮播图集。")]
        public Texture customSponsorBannerOrVideo;

        [Tooltip("机柜金属拉丝与防撞软胶微法线贴图。")]
        public Texture2D hardwareMicroNormalMap;

        [Tooltip("可选：自定义广告牌网格（若留空则自动生成程序化3D防撞软垫+遮阳格栅+背部A字钢架完整球场围挡）。")]
        public Mesh customOverridePerimeterMesh;

        // =====================================================================
        // 2. Pitch Dimensions & Perimeter Layout
        // =====================================================================
        [Header("2. FIFA Pitch Alignment & Perimeter Layout")]
        public FC26AdBoardPerimeterLayout perimeterLayout = FC26AdBoardPerimeterLayout.Full360StadiumLoop;
        [Range(40f, 120f)] public float pitchLength = 105.0f;
        [Range(25f, 90f)]  public float pitchWidth = 68.0f;
        public bool generateRearSteelStruts = true;
        public bool enableBallBounceCollider = true;
        public FC26AdBoardDimensions boardDimensions = FC26AdBoardDimensions.DefaultFIFA;

        // =====================================================================
        // 3. Explicit Scroll / Hold / Transition Timing (in Seconds!)
        // =====================================================================
        [Header("3. Explicit Scroll Speed & Timing Durations (Seconds)")]
        [Tooltip("Edit模式下也在 Scene / Game 视图实时预览横向流动与百叶窗/滚筒转场动画。")]
        public bool previewAnimationInEditMode = true;

        [Tooltip("AutoDirectorCycle 默认顺序：竖向百叶窗 → 竖向百叶窗 → 上下滚筒切换 → 横向百叶窗 → 竖向百叶窗 → 上下滚筒 → 交错滑条 → 环场流光！")]
        public FC26LEDTransitionStyle transitionStyle = FC26LEDTransitionStyle.AutoDirectorCycle;

        [Tooltip("横向流动速度（推荐 0.030 ~ 0.050 慢速舒缓流动，观众能清晰看清所有文字；负数反向，0 为静止）。")]
        [Range(-0.35f, 0.35f)] public float horizontalScrollSpeed = 0.038f;

        [Tooltip("每条广告【横向滚动时长（秒）】：实打实的画面滚动秒数，不会被转场动画占用！")]
        [Range(0.0f, 30.0f)] public float scrollDuration = 4.2f;

        [Tooltip("每条广告【静止停留时长（秒）】：设为 0 则全程保持慢速横向流动；设为 >0（如 2.5 秒）则滚动结束后平滑停住指定秒数再切下一条！")]
        [Range(0.0f, 20.0f)] public float staticHoldDuration = 0.0f;

        [Tooltip("每条广告切换时的【百叶窗 / 滚筒翻转时长（秒）】。")]
        [Range(0.40f, 4.0f)] public float transitionDuration = 1.35f;

        [Range(0, 5)] public int lockedSponsorIndex = 0;
        [Range(1, 8)] public int atlasRowCount = 6;
        [Range(0.0f, 1.5f)] public float staticHoldMicroFX = 0.85f;
        [Range(0.0f, 2.5f)] public float sheenSweepSpeed = 0.35f;
        [Range(0.0f, 0.65f)] public float sheenSweepIntensity = 0.14f;

        // =====================================================================
        // 4. SMD RGB Diode Matrix & Daylight Louver Optics
        // =====================================================================
        [Header("4. SMD RGB Diode Pitch & Physical Louver Optics")]
        public FC26LEDPixelPitchPreset pixelPitchPreset = FC26LEDPixelPitchPreset.P8_StadiumStandard_112px;
        [Range(0.4f, 3.5f)] public float ledLuminanceGain = 1.38f;
        [Range(0.75f, 1.45f)] public float displayContrast = 1.08f;
        [Range(0.0f, 1.0f)] public float closeUpDiodeSharpness = 0.88f;
        [Range(0.0f, 1.0f)] public float horizontalLouverContrast = 0.65f;
        [Range(0.0f, 0.06f)] public float moduleCalibrationVariance = 0.026f;
        [Range(0.0f, 1.2f)] public float viewAngleFalloff = 0.42f;
        [Range(0.0f, 0.20f)] public float cameraShutterScanline = 0.035f;

        // =====================================================================
        // 5. Cabinet Cushion & Rear Steel Hardware Palette
        // =====================================================================
        [Header("5. Safety Cushion & Rear Steel Frame Finish")]
        public Color topSafetyPadColor = new Color(0.11f, 0.12f, 0.14f, 1f);
        public Color topSafetyStripeColor = new Color(0.90f, 0.93f, 0.97f, 1f);
        public Color cabinetChassisColor = new Color(0.065f, 0.072f, 0.085f, 1f);
        public Color rearSteelStrutColor = new Color(0.22f, 0.24f, 0.27f, 1f);

        public const int CurrentMeshSchemaVersion = 6;

        [SerializeField, HideInInspector] private Mesh generatedPerimeterMesh;
        [SerializeField, HideInInspector] private Material sharedLEDMaterial;
        [SerializeField, HideInInspector] private Material sharedHardwareMaterial;
        [SerializeField, HideInInspector] private PhysicMaterial sharedBoardPhysicMaterial;
        [SerializeField, HideInInspector] private int _builtMeshSchemaVersion;

        private static readonly int PropUseCustomTime = Shader.PropertyToID("_FC26_LED_UseCustomTime");

        public float TotalSlotCycleSeconds =>
            Mathf.Max(0.5f, Mathf.Max(0f, scrollDuration) + Mathf.Max(0f, staticHoldDuration)) + Mathf.Max(0.30f, transitionDuration);

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                Shader.SetGlobalFloat(PropUseCustomTime, 0.0f);
            }

            TryAutoBindDefaultTextures();
            if (_builtMeshSchemaVersion < CurrentMeshSchemaVersion)
            {
                if (boardDimensions.bannerRepeatLength < 9.0f)
                    boardDimensions.bannerRepeatLength = 10.40f;
                if (boardDimensions.cabinetModuleLength < 2.0f)
                    boardDimensions.cabinetModuleLength = 2.60f;

                if (_builtMeshSchemaVersion < 6)
                {
                    atlasRowCount = 6;
                    transitionStyle = FC26LEDTransitionStyle.AutoDirectorCycle;
                    previewAnimationInEditMode = true;
                    horizontalScrollSpeed = 0.038f;
                    scrollDuration = 4.2f;
                    staticHoldDuration = 0.0f;
                    transitionDuration = 1.35f;
                    staticHoldMicroFX = 0.85f;
                    sheenSweepSpeed = 0.35f;
                    sheenSweepIntensity = 0.14f;
                    moduleCalibrationVariance = 0.026f;
                }

                RebuildPerimeterBoards(forceRebuildMesh: true);
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(this);
#endif
            }
            else
            {
                RebuildPerimeterIfNeeded();
            }
            EnsureCameraShowcaseAttached();
            SyncMaterialProperties();
        }

        public void EnsureCameraShowcaseAttached()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;
            var helper = mainCam.GetComponent<FC26AdBoardCameraShowcase>();
            if (helper == null)
            {
                helper = mainCam.gameObject.AddComponent<FC26AdBoardCameraShowcase>();
            }
            if (helper.adBoardController == null)
            {
                helper.adBoardController = this;
            }
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                Shader.SetGlobalFloat(PropUseCustomTime, 0.0f);
            }
        }

        private void OnValidate()
        {
            TryAutoBindDefaultTextures();
            SyncMaterialProperties();
        }

        public void TryAutoBindDefaultTextures()
        {
#if UNITY_EDITOR
            const string texRoot = "Assets/FC26StadiumAdBoardsPro/Runtime/Textures/";
            if (defaultSponsorAtlas == null)
                defaultSponsorAtlas = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texRoot + "T_FC26_LEDSponsorAtlas.png");
            if (hardwareMicroNormalMap == null)
                hardwareMicroNormalMap = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texRoot + "T_FC26_CabinetHardwareNormal.png");
#endif
        }

        public float ActivePixelsPerHeight
        {
            get
            {
                switch (pixelPitchPreset)
                {
                    case FC26LEDPixelPitchPreset.P6_UltraFine_140px: return 140f;
                    case FC26LEDPixelPitchPreset.P10_ClassicOutdoor_84px: return 84f;
                    case FC26LEDPixelPitchPreset.P8_StadiumStandard_112px:
                    default: return 112f;
                }
            }
        }

        public void AssignSavedAssets(Mesh savedMesh, Material ledMat, Material hwMat, PhysicMaterial physMat)
        {
            if (savedMesh != null) generatedPerimeterMesh = savedMesh;
            if (ledMat != null) sharedLEDMaterial = ledMat;
            if (hwMat != null) sharedHardwareMaterial = hwMat;
            if (sharedBoardPhysicMaterial == null && physMat != null) sharedBoardPhysicMaterial = physMat;
            _builtMeshSchemaVersion = CurrentMeshSchemaVersion;
            RebuildPerimeterBoards(forceRebuildMesh: false);
            SyncMaterialProperties();
        }

        public void RebuildPerimeterIfNeeded()
        {
            Transform child = transform.Find(MeshChildName);
            if (child == null || (customOverridePerimeterMesh == null && generatedPerimeterMesh == null)
                || sharedLEDMaterial == null || sharedHardwareMaterial == null)
            {
                RebuildPerimeterBoards(forceRebuildMesh: generatedPerimeterMesh == null);
            }
        }

        public void RebuildPerimeterBoards(bool forceRebuildMesh = true)
        {
            if (customOverridePerimeterMesh == null && (forceRebuildMesh || generatedPerimeterMesh == null))
            {
                Mesh freshMesh = ProceduralAdBoardMeshBuilder.BuildStadiumPerimeterMesh(
                    pitchWidth, pitchLength, boardDimensions, perimeterLayout, generateRearSteelStruts);
#if UNITY_EDITOR
                if (generatedPerimeterMesh != null && UnityEditor.AssetDatabase.Contains(generatedPerimeterMesh))
                {
                    generatedPerimeterMesh.Clear();
                    UnityEditor.EditorUtility.CopySerialized(freshMesh, generatedPerimeterMesh);
                    UnityEditor.EditorUtility.SetDirty(generatedPerimeterMesh);
                    DestroyImmediate(freshMesh);
                }
                else
                {
                    generatedPerimeterMesh = freshMesh;
                }
#else
                generatedPerimeterMesh = freshMesh;
#endif
                _builtMeshSchemaVersion = CurrentMeshSchemaVersion;
            }

            EnsureMaterials();

            Transform childTr = transform.Find(MeshChildName);
            GameObject childGo;
            if (childTr == null)
            {
                childGo = new GameObject(MeshChildName);
                childGo.transform.SetParent(transform, false);
            }
            else
            {
                childGo = childTr.gameObject;
            }

            childGo.transform.localPosition = Vector3.zero;
            childGo.transform.localRotation = Quaternion.identity;
            childGo.transform.localScale = Vector3.one;

            Mesh activeMesh = customOverridePerimeterMesh != null ? customOverridePerimeterMesh : generatedPerimeterMesh;

            var mf = childGo.GetComponent<MeshFilter>();
            if (mf == null) mf = childGo.AddComponent<MeshFilter>();
            mf.sharedMesh = activeMesh;

            var mr = childGo.GetComponent<MeshRenderer>();
            if (mr == null) mr = childGo.AddComponent<MeshRenderer>();
            if (activeMesh != null && activeMesh.subMeshCount >= 2)
            {
                mr.sharedMaterials = new[] { sharedLEDMaterial, sharedHardwareMaterial };
            }
            else
            {
                mr.sharedMaterial = sharedLEDMaterial;
            }
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var mc = childGo.GetComponent<MeshCollider>();
            if (enableBallBounceCollider && activeMesh != null)
            {
                if (mc == null) mc = childGo.AddComponent<MeshCollider>();
                mc.sharedMesh = activeMesh;
                mc.sharedMaterial = sharedBoardPhysicMaterial;
            }
            else if (mc != null)
            {
                if (Application.isPlaying) Destroy(mc);
                else DestroyImmediate(mc);
            }

            SyncMaterialProperties();
        }

        private void EnsureMaterials()
        {
            if (sharedLEDMaterial == null)
            {
                Shader ledSh = Shader.Find(LEDShaderName);
                if (ledSh != null)
                {
                    sharedLEDMaterial = new Material(ledSh) { name = "M_FC26_StadiumLEDDisplay_Runtime" };
                }
            }

            if (sharedHardwareMaterial == null)
            {
                Shader hwSh = Shader.Find(HardwareShaderName);
                if (hwSh != null)
                {
                    sharedHardwareMaterial = new Material(hwSh) { name = "M_FC26_AdBoardHardware_Runtime" };
                }
            }

            if (sharedBoardPhysicMaterial == null)
            {
                sharedBoardPhysicMaterial = new PhysicMaterial("PM_FC26_AdBoardBounce")
                {
                    bounciness = 0.62f,
                    dynamicFriction = 0.32f,
                    staticFriction = 0.36f,
                    bounceCombine = PhysicMaterialCombine.Maximum,
                    frictionCombine = PhysicMaterialCombine.Average
                };
            }
        }

        public void SyncMaterialProperties()
        {
            EnsureMaterials();

            if (sharedLEDMaterial != null)
            {
                sharedLEDMaterial.SetTexture("_SponsorAtlas", defaultSponsorAtlas);
                sharedLEDMaterial.SetFloat("_AtlasRowCount", Mathf.Max(1, atlasRowCount));
                sharedLEDMaterial.SetTexture("_CustomBannerMap", customSponsorBannerOrVideo);
                sharedLEDMaterial.SetFloat("_UseCustomBanner", customSponsorBannerOrVideo != null ? 1f : 0f);

                sharedLEDMaterial.SetFloat("_ScrollSpeed", horizontalScrollSpeed);
                sharedLEDMaterial.SetFloat("_ScrollDuration", Mathf.Max(0f, scrollDuration));
                sharedLEDMaterial.SetFloat("_StaticHoldDuration", Mathf.Max(0f, staticHoldDuration));
                sharedLEDMaterial.SetFloat("_TransitionDuration", Mathf.Max(0.30f, transitionDuration));
                sharedLEDMaterial.SetInt("_TransitionStyle", (int)transitionStyle);
                sharedLEDMaterial.SetInt("_LockedBannerIndex", Mathf.Clamp(lockedSponsorIndex, 0, Mathf.Max(0, atlasRowCount - 1)));
                sharedLEDMaterial.SetFloat("_IntraFXIntensity", staticHoldMicroFX);
                sharedLEDMaterial.SetFloat("_SheenSweepSpeed", sheenSweepSpeed);
                sharedLEDMaterial.SetFloat("_SheenSweepIntensity", sheenSweepIntensity);

                sharedLEDMaterial.SetFloat("_EmissionNits", ledLuminanceGain);
                sharedLEDMaterial.SetFloat("_DisplayContrast", displayContrast);
                sharedLEDMaterial.SetFloat("_PixelsPerHeight", ActivePixelsPerHeight);
                sharedLEDMaterial.SetFloat("_DiodeSharpness", closeUpDiodeSharpness);
                sharedLEDMaterial.SetFloat("_LouverDarkness", horizontalLouverContrast);
                sharedLEDMaterial.SetFloat("_ModuleVariance", moduleCalibrationVariance);
                sharedLEDMaterial.SetFloat("_CabinetSeamWidth", 0f);
                sharedLEDMaterial.SetFloat("_ViewAngleFalloff", viewAngleFalloff);
                sharedLEDMaterial.SetFloat("_ShutterScanline", cameraShutterScanline);
#if UNITY_EDITOR
                if (UnityEditor.AssetDatabase.Contains(sharedLEDMaterial))
                {
                    UnityEditor.EditorUtility.SetDirty(sharedLEDMaterial);
                }
#endif
            }

            if (sharedHardwareMaterial != null)
            {
                sharedHardwareMaterial.SetColor("_TopPadColor", topSafetyPadColor);
                sharedHardwareMaterial.SetColor("_SafetyAccentColor", topSafetyStripeColor);
                sharedHardwareMaterial.SetColor("_CabinetFrameColor", cabinetChassisColor);
                sharedHardwareMaterial.SetColor("_SteelStrutColor", rearSteelStrutColor);
                sharedHardwareMaterial.SetTexture("_MicroNormalMap", hardwareMicroNormalMap);
            }
        }
    }
}
