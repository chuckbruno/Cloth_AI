using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FC26PitchTurfPro
{
    /// <summary>
    /// Master controller for an EA Sports FC 26 style FIFA 11v11 Soccer Pitch & Hybrid 3D Grass System.
    /// - Builds and manages the standard 105m x 68m FIFA pitch ground + physics collider + chalk lines.
    /// - Renders 3-Ring GPU-instanced, world-grid-snapped, frustum-culled Micro-Sod 3D grass patches
    ///   around active cameras with Coverage-Preserving Width Boost (zero bare gaps, zero CPU GC, 2-3 DrawCalls).
    /// - Provides ready-to-use Inspector slots for custom grass meshes and custom PBR grass textures.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FC26PitchController : MonoBehaviour
    {
        public const string GroundChildName = "PitchSurface_Ground";
        public const string PitchShaderName = "FC26PitchTurfPro/FC26PitchSurface";
        public const string GrassBladeShaderName = "FC26PitchTurfPro/FC26GrassBlades";

        // =====================================================================
        // 1. Custom Asset Slots (预留草模型与贴图槽位 — 留空自动使用高精度散点草皮块)
        // =====================================================================
        [Header("1. Custom Grass Model & Texture Slots (Optional)")]
        [Tooltip("留空自动使用内置FC26散点式多叶草皮块模型；也可拖入你自己的草叶/草簇 Mesh (.fbx)。")]
        public Mesh customGrassBladeMesh;

        [Tooltip("草叶颜色与透明通道贴图 (RGB=颜色, A=Alpha裁剪)。留空则使用程序化叶脉着色。")]
        public Texture2D customGrassBladeAlbedoAlpha;

        [Range(0.05f, 0.9f)]
        [Tooltip("使用自定义草叶贴图时的 Alpha 裁剪阈值。")]
        public float customBladeAlphaCutoff = 0.35f;

        [Tooltip("可选：自定义草叶法线贴图。")]
        public Texture2D customGrassBladeNormal;

        [Tooltip("可选：球场基底草皮颜色贴图 (Tileable)。留空则使用程序化视差草根细节。")]
        public Texture2D customGroundAlbedo;

        [Tooltip("可选：球场基底草皮法线贴图 (Tileable)。")]
        public Texture2D customGroundNormal;

        [Tooltip("可选：球场基底 Roughness(R) / AO(G) 贴图。")]
        public Texture2D customGroundMaskAO;

        [Tooltip("可选：自定义球场徽章或割草图案遮罩 (R通道)。")]
        public Texture2D customPatternMask;

        [Range(0.2f, 5.0f)]
        public float customGroundTiling = 0.74f;

        // =====================================================================
        // 2. Performance & 3-Ring LOD Density (性能档位与浓密度倍率)
        // =====================================================================
        [Header("2. Performance & Grass Carpet Density")]
        [Tooltip("兼顾帧率与浓密度的三环预设：High_FC26Match 约3700叶/m²，Ultra 约6500叶/m²。")]
        public FC26GrassQualityPreset qualityPreset = FC26GrassQualityPreset.High_FC26Match;

        [Range(0.5f, 2.2f)]
        [Tooltip("草地整体浓密度倍率（保持可视距离不变，直接加密每平米草叶数量，默认 1.15 倍已非常浓密）。")]
        public float grassDensityMultiplier = 1.15f;

        [Tooltip("是否启用 3D 立体草叶渲染。")]
        public bool enable3DGrassBlades = true;

        [Tooltip("GPU 顶点着色器视锥裁剪（强烈建议开启，剔除镜头外 >65% 草叶，大幅提升帧率）。")]
        public bool enableGpuFrustumCulling = true;

        [Tooltip("是否让超近景草叶自身投射阴影（默认关闭以保持极高帧率；草叶始终会【接收】球门/足球/球员投射的软阴影！）。")]
        public bool castGrassBladeShadows = false;

        [Range(6, 18)]
        [Tooltip("内置单个散点草皮块包含的草叶数量（推荐 13~15 片纤细草叶/块，浓密细腻不露底）。")]
        public int bladesPerMicroPatch = 14;

        [Tooltip("当 Quality Preset 设为 Custom 时生效的自定义三环密度参数。")]
        public FC26RingSettings customRingSettings = FC26RingSettings.FromPreset(FC26GrassQualityPreset.High_FC26Match);

        // =====================================================================
        // 3. FIFA Regulation Pitch Dimensions & Chalk Markings (国际足联标准尺寸)
        // =====================================================================
        [Header("3. FIFA Standard Pitch Dimensions (Meters)")]
        [Tooltip("FIFA 11人制标准球场长度：105米 (沿 Z 轴)。")]
        [Range(40f, 120f)]
        public float pitchLength = 105.0f;

        [Tooltip("FIFA 11人制标准球场宽度：68米 (沿 X 轴)。")]
        [Range(25f, 90f)]
        public float pitchWidth = 68.0f;

        [Tooltip("边线与底线外的缓冲区真草宽度（米）。")]
        [Range(2.0f, 15.0f)]
        public float apronMargin = 7.0f;

        [Tooltip("草皮外圈体育场技术边缘宽度（米）。")]
        [Range(0.0f, 12.0f)]
        public float outerSurroundBorder = 4.0f;

        [Tooltip("国际足联标准白线宽度：0.12米 (12厘米)。")]
        [Range(0.08f, 0.20f)]
        public float chalkLineWidth = 0.12f;

        [Range(0.0f, 1.0f)]
        public float chalkStrength = 0.94f;

        public Color chalkColor = new Color(0.95f, 0.97f, 0.96f, 1f);

        // =====================================================================
        // 4. FC26 Turf Aesthetics, Mowing Stripes & Shading (FC26视觉风格与阴影质感)
        // =====================================================================
        [Header("4. FC26 Mowing Stripes & Realistic Grass Shading")]
        public FC26TurfColorTheme colorTheme = FC26TurfColorTheme.FC26_EuropeanDaylight;

        public FC26MowingPattern mowingPattern = FC26MowingPattern.ClassicTransverseStripes;

        [Range(6, 30)]
        [Tooltip("全场横向割草条纹数量（标准 FIFA/FC26 球场为 18 道）。")]
        public int mowingStripeCount = 18;

        [Range(0.0f, 0.40f)]
        [Tooltip("阴阳割草条纹明暗对比度。")]
        public float stripeContrast = 0.16f;

        [Range(0.0f, 1.0f)]
        [Tooltip("各向异性草丝光泽强度（随镜头角度与阳光方向真实变化的草皮丝绒高光）。")]
        public float anisotropicSheen = 0.44f;

        public Color lushLightGreen = new Color(0.215f, 0.495f, 0.142f, 1f);
        public Color lushDarkGreen = new Color(0.162f, 0.410f, 0.108f, 1f);
        public Color rootSoilColor = new Color(0.145f, 0.185f, 0.088f, 1f);
        public Color chlorophyllTipTint = new Color(0.34f, 0.58f, 0.18f, 1f);

        [Header("5. 3D Grass Blade Physical Profile & Wind")]
        [Range(0.020f, 0.090f)]
        [Tooltip("球场修剪草叶高度（默认 0.039m 呈现厚实绿茵绒毯感）。")]
        public float bladeHeight = 0.039f;

        [Range(0.6f, 3.0f)]
        [Tooltip("草叶宽度倍率（调高可进一步增加叶片遮盖浓密度）。")]
        public float bladeWidthMultiplier = 1.25f;

        [Range(0.0f, 0.7f)]
        public float mowingPhysicalLean = 0.36f;

        [Range(0.0f, 0.7f)]
        public float naturalBladeCurve = 0.28f;

        [Range(0.0f, 0.50f)]
        [Tooltip("近景草叶根尖对比度（零均值平衡设计：近看立体分明，远看自动归零不发黑、不闪烁）。")]
        public float rootAmbientOcclusion = 0.22f;

        [Range(0.0f, 1.4f)]
        [Tooltip("逆光叶绿素次表面透光强度 (Subsurface Scattering)。")]
        public float subsurfaceScattering = 0.58f;

        [Range(0.05f, 0.8f)]
        public float specularSmoothness = 0.34f;

        [Range(0.0f, 1.0f)]
        [Tooltip("球门区与点球点的真实踩踏磨损强度。")]
        public float matchWearIntensity = 0.20f;

        [Range(0.0f, 5.0f)]
        public float windSpeed = 1.55f;

        [Range(0.0f, 0.035f)]
        public float windStrength = 0.007f;

        // =====================================================================
        // 6. Interactive Ball & Player Trampling (足球/球员压草与接触阴影)
        // =====================================================================
        [Header("6. Interactive Ball / Player Grass Trampling")]
        [Tooltip("自动追踪场景中的足球 (Rigidbody / SphereCollider)，让足球底部压弯草叶并产生真实接触阴影。")]
        public bool autoTrackSoccerBalls = true;

        [Tooltip("可手动指定需要压草的足球或球员脚部 Transform（最多同时生效 8 个）。")]
        public List<Transform> customTrampleTargets = new List<Transform>();

        [Range(0.06f, 0.45f)]
        public float defaultTrampleRadius = 0.12f;

        // =====================================================================
        // Serialized / Cached References
        // =====================================================================
        [SerializeField, HideInInspector] private Material sharedGroundMaterial;
        [SerializeField, HideInInspector] private Mesh generatedGroundMesh;
        [SerializeField, HideInInspector] private PhysicMaterial sharedTurfPhysicMaterial;

        private Mesh _proceduralPatchMesh;
        private int _builtPatchBladeCount = -1;
        private Material _ring0GrassMat;
        private Material _ring1GrassMat;
        private Material _ring2GrassMat;
        private readonly Vector4[] _trampleBuffer = new Vector4[8];
        private readonly List<SphereCollider> _autoBallsCache = new List<SphereCollider>(4);
        private float _nextAutoBallScanTime;

        // Shader Property IDs
        private static readonly int PropPitchWorldToLocal = Shader.PropertyToID("_FC26_PitchWorldToLocal");
        private static readonly int PropPitchLocalToWorld = Shader.PropertyToID("_FC26_PitchLocalToWorld");
        private static readonly int PropTrampleCount = Shader.PropertyToID("_FC26_TrampleCount");
        private static readonly int PropTrampleSpheres = Shader.PropertyToID("_FC26_TrampleSpheres");

        private static readonly int PropRenderCamPos = Shader.PropertyToID("_RenderCameraPosWS");
        private static readonly int PropRenderCamFwd = Shader.PropertyToID("_RenderCameraFwdWS");
        private static readonly int PropFrustumMinCos = Shader.PropertyToID("_FrustumMinCos");
        private static readonly int PropRingGridSide = Shader.PropertyToID("_RingGridSide");
        private static readonly int PropRingCellSpacing = Shader.PropertyToID("_RingCellSpacing");
        private static readonly int PropRingInnerRadius = Shader.PropertyToID("_RingInnerRadius");
        private static readonly int PropRingOuterRadius = Shader.PropertyToID("_RingOuterRadius");
        private static readonly int PropRingWidthBoost = Shader.PropertyToID("_RingCoverageWidthBoost");
        private static readonly int PropEnableFrustumCull = Shader.PropertyToID("_EnableShaderFrustumCull");
        private static readonly int PropIsProceduralPatch = Shader.PropertyToID("_IsProceduralPatch");

        public FC26RingSettings ActiveRingSettings =>
            qualityPreset == FC26GrassQualityPreset.Custom
                ? customRingSettings
                : FC26RingSettings.FromPreset(qualityPreset);

        public Mesh ActiveGrassMesh => customGrassBladeMesh != null ? customGrassBladeMesh : EnsureProceduralPatchMesh();

        public void GetDensityAdjustedGrid(int baseSide, float baseSpacing, out int outSide, out float outSpacing)
        {
            float sqrtD = Mathf.Sqrt(Mathf.Clamp(grassDensityMultiplier, 0.35f, 3.0f));
            outSide = Mathf.Clamp(Mathf.RoundToInt(baseSide * sqrtD), 16, 620);
            outSpacing = Mathf.Max(0.022f, baseSpacing / sqrtD);
        }

        public int TotalSubmittedInstances
        {
            get
            {
                if (!enable3DGrassBlades) return 0;
                var r = ActiveRingSettings;
                GetDensityAdjustedGrid(r.ring0GridSide, r.ring0CellSpacing, out int s0, out _);
                int count = s0 * s0;
                if (r.enableRing1)
                {
                    GetDensityAdjustedGrid(r.ring1GridSide, r.ring1CellSpacing, out int s1, out _);
                    count += s1 * s1;
                }
                if (r.enableRing2)
                {
                    GetDensityAdjustedGrid(r.ring2GridSide, r.ring2CellSpacing, out int s2, out _);
                    count += s2 * s2;
                }
                return count;
            }
        }

        public float HeroBladesPerSquareMeter
        {
            get
            {
                var r = ActiveRingSettings;
                GetDensityAdjustedGrid(r.ring0GridSide, r.ring0CellSpacing, out _, out float sp0);
                int blades = customGrassBladeMesh != null ? 1 : bladesPerMicroPatch;
                return blades / Mathf.Max(0.0001f, sp0 * sp0);
            }
        }

        private void OnEnable()
        {
            TryAutoBindDefaultTurfTextures();
            ApplyColorThemeIfPreset();
            RebuildPitchGroundIfNeeded();
            EnsureGrassRingMaterials();
            SyncAllMaterialProperties();

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        public void TryAutoBindDefaultTurfTextures()
        {
#if UNITY_EDITOR
            const string texRoot = "Assets/FC26PitchTurfPro/Runtime/Textures/";
            if (customGroundAlbedo == null)
                customGroundAlbedo = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texRoot + "T_FC26_TurfAlbedo.png");
            if (customGroundNormal == null)
                customGroundNormal = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texRoot + "T_FC26_TurfNormal.png");
            if (customGroundMaskAO == null)
                customGroundMaskAO = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(texRoot + "T_FC26_TurfMaskAO.png");
#endif
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            CleanupRuntimeMaterials();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            CleanupRuntimeMaterials();
            if (_proceduralPatchMesh != null)
            {
                if (Application.isPlaying) Destroy(_proceduralPatchMesh);
                else DestroyImmediate(_proceduralPatchMesh);
                _proceduralPatchMesh = null;
            }
        }

        private void OnValidate()
        {
            ApplyColorThemeIfPreset();
            if (_builtPatchBladeCount != bladesPerMicroPatch)
            {
                RebuildProceduralTuftMesh();
            }
            SyncAllMaterialProperties();
        }

        private void Update()
        {
            UpdateGlobalPitchAndTrampleUniforms();
        }

        public void ApplyColorThemeIfPreset()
        {
            switch (colorTheme)
            {
                case FC26TurfColorTheme.FC26_EuropeanDaylight:
                    lushLightGreen = new Color(0.215f, 0.495f, 0.142f, 1f);
                    lushDarkGreen = new Color(0.162f, 0.410f, 0.108f, 1f);
                    rootSoilColor = new Color(0.145f, 0.185f, 0.088f, 1f);
                    chlorophyllTipTint = new Color(0.34f, 0.58f, 0.18f, 1f);
                    break;

                case FC26TurfColorTheme.FC26_NightFloodlight:
                    lushLightGreen = new Color(0.175f, 0.465f, 0.155f, 1f);
                    lushDarkGreen = new Color(0.128f, 0.375f, 0.118f, 1f);
                    rootSoilColor = new Color(0.115f, 0.165f, 0.082f, 1f);
                    chlorophyllTipTint = new Color(0.29f, 0.55f, 0.20f, 1f);
                    break;

                case FC26TurfColorTheme.WembleyAutumnLush:
                    lushLightGreen = new Color(0.235f, 0.475f, 0.135f, 1f);
                    lushDarkGreen = new Color(0.178f, 0.390f, 0.102f, 1f);
                    rootSoilColor = new Color(0.155f, 0.180f, 0.082f, 1f);
                    chlorophyllTipTint = new Color(0.37f, 0.55f, 0.17f, 1f);
                    break;
            }
        }

        public void AssignSavedGroundAssets(Mesh savedMesh, Material savedMat, PhysicMaterial savedPhysMat)
        {
            if (savedMesh != null) generatedGroundMesh = savedMesh;
            if (savedMat != null) sharedGroundMaterial = savedMat;
            if (savedPhysMat != null) sharedTurfPhysicMaterial = savedPhysMat;
            RebuildPitchGround(forceRebuildMesh: false);
            SyncAllMaterialProperties();
        }

        public void RebuildPitchGroundIfNeeded()
        {
            Transform child = transform.Find(GroundChildName);
            if (child == null || generatedGroundMesh == null || sharedGroundMaterial == null)
            {
                RebuildPitchGround(forceRebuildMesh: generatedGroundMesh == null);
            }
            else
            {
                UpdateGroundColliderSize(child.gameObject);
            }
        }

        public void RebuildPitchGround(bool forceRebuildMesh = true)
        {
            float totalW = pitchWidth + (apronMargin + outerSurroundBorder) * 2f;
            float totalL = pitchLength + (apronMargin + outerSurroundBorder) * 2f;

            if (forceRebuildMesh || generatedGroundMesh == null)
            {
                generatedGroundMesh = ProceduralPitchAndTuftMeshBuilder.BuildStadiumPitchMesh(totalW, totalL, 52, 76);
            }

            if (sharedGroundMaterial == null)
            {
                Shader surfShader = Shader.Find(PitchShaderName);
                if (surfShader != null)
                {
                    sharedGroundMaterial = new Material(surfShader)
                    {
                        name = "M_FC26_PitchSurface_Runtime"
                    };
                }
            }

            if (sharedTurfPhysicMaterial == null)
            {
                sharedTurfPhysicMaterial = new PhysicMaterial("PM_FC26_StadiumTurf")
                {
                    bounciness = 0.34f,
                    dynamicFriction = 0.44f,
                    staticFriction = 0.48f,
                    frictionCombine = PhysicMaterialCombine.Average,
                    bounceCombine = PhysicMaterialCombine.Average
                };
            }

            Transform groundTr = transform.Find(GroundChildName);
            GameObject groundGo;
            if (groundTr == null)
            {
                groundGo = new GameObject(GroundChildName);
                groundGo.transform.SetParent(transform, false);
            }
            else
            {
                groundGo = groundTr.gameObject;
            }

            groundGo.transform.localPosition = Vector3.zero;
            groundGo.transform.localRotation = Quaternion.identity;
            groundGo.transform.localScale = Vector3.one;

            var mf = groundGo.GetComponent<MeshFilter>();
            if (mf == null) mf = groundGo.AddComponent<MeshFilter>();
            mf.sharedMesh = generatedGroundMesh;

            var mr = groundGo.GetComponent<MeshRenderer>();
            if (mr == null) mr = groundGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedGroundMaterial;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.On;

            UpdateGroundColliderSize(groundGo);
            SyncAllMaterialProperties();
        }

        private void UpdateGroundColliderSize(GameObject groundGo)
        {
            float totalW = pitchWidth + (apronMargin + outerSurroundBorder) * 2f;
            float totalL = pitchLength + (apronMargin + outerSurroundBorder) * 2f;

            var col = groundGo.GetComponent<BoxCollider>();
            if (col == null) col = groundGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.25f, 0f);
            col.size = new Vector3(totalW, 0.5f, totalL);
            if (sharedTurfPhysicMaterial != null)
            {
                col.sharedMaterial = sharedTurfPhysicMaterial;
            }
        }

        private Mesh EnsureProceduralPatchMesh()
        {
            if (_proceduralPatchMesh == null || _builtPatchBladeCount != bladesPerMicroPatch)
            {
                RebuildProceduralTuftMesh();
            }
            return _proceduralPatchMesh;
        }

        public void RebuildProceduralTuftMesh()
        {
            if (_proceduralPatchMesh != null)
            {
                if (Application.isPlaying) Destroy(_proceduralPatchMesh);
                else DestroyImmediate(_proceduralPatchMesh);
            }
            _proceduralPatchMesh = ProceduralPitchAndTuftMeshBuilder.BuildGrassTuftMesh(bladesPerMicroPatch, 2, 0.135f);
            _builtPatchBladeCount = bladesPerMicroPatch;
        }

        private void EnsureGrassRingMaterials()
        {
            Shader bladeShader = Shader.Find(GrassBladeShaderName);
            if (bladeShader == null) return;

            if (_ring0GrassMat == null || _ring0GrassMat.shader != bladeShader)
            {
                _ring0GrassMat = new Material(bladeShader)
                {
                    name = "M_FC26_GrassBlades_Ring0_Hero",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (_ring1GrassMat == null || _ring1GrassMat.shader != bladeShader)
            {
                _ring1GrassMat = new Material(bladeShader)
                {
                    name = "M_FC26_GrassBlades_Ring1_Near",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (_ring2GrassMat == null || _ring2GrassMat.shader != bladeShader)
            {
                _ring2GrassMat = new Material(bladeShader)
                {
                    name = "M_FC26_GrassBlades_Ring2_Broadcast",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
        }

        private void CleanupRuntimeMaterials()
        {
            DestroyMatSafe(ref _ring0GrassMat);
            DestroyMatSafe(ref _ring1GrassMat);
            DestroyMatSafe(ref _ring2GrassMat);
        }

        private static void DestroyMatSafe(ref Material m)
        {
            if (m == null) return;
            if (Application.isPlaying) Destroy(m);
            else DestroyImmediate(m);
            m = null;
        }

        public void SyncAllMaterialProperties()
        {
            EnsureGrassRingMaterials();

            if (sharedGroundMaterial != null)
            {
                ApplySurfaceMaterialProperties(sharedGroundMaterial);
            }

            Mesh activeBladeMesh = ActiveGrassMesh;
            bool isProcedural = customGrassBladeMesh == null;
            Bounds meshBounds = activeBladeMesh != null ? activeBladeMesh.bounds : new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
            float refHeight = isProcedural ? 1.0f : Mathf.Max(0.001f, meshBounds.size.y);
            float minY = isProcedural ? 0.0f : meshBounds.min.y;

            FC26RingSettings rings = ActiveRingSettings;

            if (_ring0GrassMat != null)
            {
                GetDensityAdjustedGrid(rings.ring0GridSide, rings.ring0CellSpacing, out int s0, out float sp0);
                ApplyBladeMaterialCommon(_ring0GrassMat, refHeight, minY, isProcedural);
                _ring0GrassMat.SetInt(PropRingGridSide, s0);
                _ring0GrassMat.SetFloat(PropRingCellSpacing, sp0);
                _ring0GrassMat.SetFloat(PropRingInnerRadius, 0f);
                _ring0GrassMat.SetFloat(PropRingOuterRadius, Mathf.Max(2f, rings.ring0OuterRadius));
                _ring0GrassMat.SetFloat(PropRingWidthBoost, rings.ring0WidthBoost);
            }

            if (_ring1GrassMat != null)
            {
                GetDensityAdjustedGrid(rings.ring1GridSide, rings.ring1CellSpacing, out int s1, out float sp1);
                ApplyBladeMaterialCommon(_ring1GrassMat, refHeight, minY, isProcedural);
                _ring1GrassMat.SetInt(PropRingGridSide, s1);
                _ring1GrassMat.SetFloat(PropRingCellSpacing, sp1);
                _ring1GrassMat.SetFloat(PropRingInnerRadius, Mathf.Max(0f, rings.ring1InnerRadius));
                _ring1GrassMat.SetFloat(PropRingOuterRadius, Mathf.Max(rings.ring1InnerRadius + 2f, rings.ring1OuterRadius));
                _ring1GrassMat.SetFloat(PropRingWidthBoost, rings.ring1WidthBoost);
            }

            if (_ring2GrassMat != null)
            {
                GetDensityAdjustedGrid(rings.ring2GridSide, rings.ring2CellSpacing, out int s2, out float sp2);
                ApplyBladeMaterialCommon(_ring2GrassMat, refHeight, minY, isProcedural);
                _ring2GrassMat.SetInt(PropRingGridSide, s2);
                _ring2GrassMat.SetFloat(PropRingCellSpacing, sp2);
                _ring2GrassMat.SetFloat(PropRingInnerRadius, Mathf.Max(0f, rings.ring2InnerRadius));
                _ring2GrassMat.SetFloat(PropRingOuterRadius, Mathf.Max(rings.ring2InnerRadius + 2f, rings.ring2OuterRadius));
                _ring2GrassMat.SetFloat(PropRingWidthBoost, rings.ring2WidthBoost);
            }
        }

        private void ApplySurfaceMaterialProperties(Material mat)
        {
            mat.SetTexture("_BaseGrassMap", customGroundAlbedo);
            mat.SetFloat("_UseBaseGrassMap", customGroundAlbedo != null ? 1f : 0f);
            mat.SetTexture("_GrassNormalMap", customGroundNormal);
            mat.SetFloat("_UseGrassNormalMap", customGroundNormal != null ? 1f : 0f);
            mat.SetTexture("_GrassMaskMap", customGroundMaskAO);
            mat.SetFloat("_UseGrassMaskMap", customGroundMaskAO != null ? 1f : 0f);
            mat.SetTexture("_PatternMaskMap", customPatternMask);
            mat.SetFloat("_UsePatternMaskMap", customPatternMask != null ? 1f : 0f);
            mat.SetFloat("_GroundTiling", customGroundTiling);

            mat.SetColor("_LushLightColor", lushLightGreen);
            mat.SetColor("_LushDarkColor", lushDarkGreen);
            mat.SetColor("_RootSoilColor", rootSoilColor);
            mat.SetColor("_DryTipTint", chlorophyllTipTint);
            mat.SetColor("_ChalkColor", chalkColor);

            mat.SetFloat("_PitchWidth", pitchWidth);
            mat.SetFloat("_PitchLength", pitchLength);
            mat.SetFloat("_ApronMargin", apronMargin);
            mat.SetFloat("_LineWidth", chalkLineWidth);
            mat.SetFloat("_ChalkStrength", chalkStrength);

            mat.SetInt("_MowingPattern", (int)mowingPattern);
            mat.SetFloat("_StripeCount", mowingStripeCount);
            mat.SetFloat("_StripeContrast", stripeContrast);
            mat.SetFloat("_AnisoSheen", anisotropicSheen);
            mat.SetFloat("_SpecSmoothness", specularSmoothness);
            mat.SetFloat("_SubsurfaceScatter", subsurfaceScattering);
            mat.SetFloat("_WearIntensity", matchWearIntensity);
        }

        private void ApplyBladeMaterialCommon(Material mat, float refHeight, float minY, bool isProcedural)
        {
            mat.SetTexture("_BladeAlbedoAlphaMap", customGrassBladeAlbedoAlpha);
            mat.SetFloat("_UseBladeTexture", customGrassBladeAlbedoAlpha != null ? 1f : 0f);
            mat.SetFloat("_AlphaCutoff", customBladeAlphaCutoff);
            mat.SetTexture("_BladeNormalMap", customGrassBladeNormal);
            mat.SetFloat("_UseBladeNormalMap", customGrassBladeNormal != null ? 1f : 0f);
            mat.SetTexture("_BaseGrassMap", customGroundAlbedo);
            mat.SetFloat("_UseBaseGrassMap", customGroundAlbedo != null ? 1f : 0f);
            mat.SetFloat("_GroundTiling", customGroundTiling);

            mat.SetColor("_LushLightColor", lushLightGreen);
            mat.SetColor("_LushDarkColor", lushDarkGreen);
            mat.SetColor("_RootSoilColor", rootSoilColor);
            mat.SetColor("_DryTipTint", chlorophyllTipTint);
            mat.SetColor("_ChalkColor", chalkColor);

            mat.SetFloat("_BladeHeight", bladeHeight);
            mat.SetFloat("_BladeWidthScale", bladeWidthMultiplier);
            mat.SetFloat("_MowingBend", mowingPhysicalLean);
            mat.SetFloat("_NaturalDroop", naturalBladeCurve);
            mat.SetFloat("_MeshReferenceHeight", refHeight);
            mat.SetFloat("_MeshMinY", minY);
            mat.SetFloat(PropIsProceduralPatch, isProcedural ? 1f : 0f);

            mat.SetFloat("_RootAOStrength", rootAmbientOcclusion);
            mat.SetFloat("_SpecSmoothness", specularSmoothness);
            mat.SetFloat("_AnisoSheen", anisotropicSheen);
            mat.SetFloat("_SubsurfaceScatter", subsurfaceScattering);

            mat.SetFloat("_WindSpeed", windSpeed);
            mat.SetFloat("_WindStrength", windStrength);

            mat.SetFloat("_PitchWidth", pitchWidth);
            mat.SetFloat("_PitchLength", pitchLength);
            mat.SetFloat("_ApronMargin", apronMargin);
            mat.SetFloat("_LineWidth", chalkLineWidth);
            mat.SetFloat("_ChalkStrength", chalkStrength);
            mat.SetInt("_MowingPattern", (int)mowingPattern);
            mat.SetFloat("_StripeCount", mowingStripeCount);
            mat.SetFloat("_StripeContrast", stripeContrast);
            mat.SetFloat("_WearIntensity", matchWearIntensity);
            mat.SetFloat(PropEnableFrustumCull, enableGpuFrustumCulling ? 1f : 0f);
        }

        private void UpdateGlobalPitchAndTrampleUniforms()
        {
            Shader.SetGlobalMatrix(PropPitchWorldToLocal, transform.worldToLocalMatrix);
            Shader.SetGlobalMatrix(PropPitchLocalToWorld, transform.localToWorldMatrix);

            int count = 0;

            if (customTrampleTargets != null)
            {
                for (int i = 0; i < customTrampleTargets.Count && count < 8; i++)
                {
                    Transform t = customTrampleTargets[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    float r = defaultTrampleRadius;
                    var sc = t.GetComponent<SphereCollider>();
                    if (sc != null) r = sc.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z);
                    _trampleBuffer[count++] = new Vector4(t.position.x, t.position.y, t.position.z, r);
                }
            }

            if (autoTrackSoccerBalls && count < 8)
            {
                float now = Application.isPlaying ? Time.unscaledTime : (float)(System.Environment.TickCount & 0x7FFFFFFF) * 0.001f;
                if (_autoBallsCache.Count == 0 || now >= _nextAutoBallScanTime)
                {
                    _nextAutoBallScanTime = now + 1.5f;
                    _autoBallsCache.Clear();
                    SphereCollider[] spheres = FindObjectsOfType<SphereCollider>();
                    for (int i = 0; i < spheres.Length; i++)
                    {
                        if (spheres[i] != null && spheres[i].attachedRigidbody != null)
                        {
                            _autoBallsCache.Add(spheres[i]);
                        }
                    }
                }

                for (int i = 0; i < _autoBallsCache.Count && count < 8; i++)
                {
                    SphereCollider sc = _autoBallsCache[i];
                    if (sc == null || !sc.gameObject.activeInHierarchy) continue;
                    Vector3 pos = sc.transform.TransformPoint(sc.center);
                    float r = sc.radius * Mathf.Max(sc.transform.lossyScale.x, sc.transform.lossyScale.z);
                    _trampleBuffer[count++] = new Vector4(pos.x, pos.y, pos.z, r);
                }
            }

            Shader.SetGlobalInt(PropTrampleCount, count);
            Shader.SetGlobalVectorArray(PropTrampleSpheres, _trampleBuffer);
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (!enable3DGrassBlades || !isActiveAndEnabled || cam == null) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;

            EnsureGrassRingMaterials();
            Mesh bladeMesh = ActiveGrassMesh;
            if (bladeMesh == null || _ring0GrassMat == null) return;

            UpdateGlobalPitchAndTrampleUniforms();

            float vFovRad = cam.fieldOfView * Mathf.Deg2Rad;
            float hFovRad = 2f * Mathf.Atan(Mathf.Tan(vFovRad * 0.5f) * Mathf.Max(1f, cam.aspect));
            float halfDiagRad = 0.5f * Mathf.Sqrt(vFovRad * vFovRad + hFovRad * hFovRad) + 15f * Mathf.Deg2Rad;
            float minCos = halfDiagRad >= Mathf.PI ? -1f : Mathf.Cos(Mathf.Min(Mathf.PI, halfDiagRad));

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            Vector4 camPos4 = new Vector4(camPos.x, camPos.y, camPos.z, 1f);
            Vector4 camFwd4 = new Vector4(camFwd.x, camFwd.y, camFwd.z, 0f);

            FC26RingSettings rings = ActiveRingSettings;
            float totalW = pitchWidth + apronMargin * 2f + 4f;
            float totalL = pitchLength + apronMargin * 2f + 4f;
            Bounds pitchWorldBounds = new Bounds(transform.position, new Vector3(totalW + totalL, 12f, totalW + totalL));
            ShadowCastingMode shadowMode = castGrassBladeShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            // Submit Ring 0: Hero Close-Up Ultra-Dense Carpet (1 Draw Call)
            _ring0GrassMat.SetVector(PropRenderCamPos, camPos4);
            _ring0GrassMat.SetVector(PropRenderCamFwd, camFwd4);
            _ring0GrassMat.SetFloat(PropFrustumMinCos, minCos);

            GetDensityAdjustedGrid(rings.ring0GridSide, rings.ring0CellSpacing, out int s0, out _);
            Graphics.DrawMeshInstancedProcedural(
                bladeMesh, 0, _ring0GrassMat, pitchWorldBounds, s0 * s0,
                null, shadowMode, receiveShadows: true, gameObject.layer, cam);

            // Submit Ring 1: Match Near Carpet (1 Draw Call)
            if (rings.enableRing1 && _ring1GrassMat != null)
            {
                _ring1GrassMat.SetVector(PropRenderCamPos, camPos4);
                _ring1GrassMat.SetVector(PropRenderCamFwd, camFwd4);
                _ring1GrassMat.SetFloat(PropFrustumMinCos, minCos);

                GetDensityAdjustedGrid(rings.ring1GridSide, rings.ring1CellSpacing, out int s1, out _);
                Graphics.DrawMeshInstancedProcedural(
                    bladeMesh, 0, _ring1GrassMat, pitchWorldBounds, s1 * s1,
                    null, ShadowCastingMode.Off, receiveShadows: true, gameObject.layer, cam);
            }

            // Submit Ring 2: Broadcast Transition Carpet (1 Draw Call)
            if (rings.enableRing2 && _ring2GrassMat != null)
            {
                _ring2GrassMat.SetVector(PropRenderCamPos, camPos4);
                _ring2GrassMat.SetVector(PropRenderCamFwd, camFwd4);
                _ring2GrassMat.SetFloat(PropFrustumMinCos, minCos);

                GetDensityAdjustedGrid(rings.ring2GridSide, rings.ring2CellSpacing, out int s2, out _);
                Graphics.DrawMeshInstancedProcedural(
                    bladeMesh, 0, _ring2GrassMat, pitchWorldBounds, s2 * s2,
                    null, ShadowCastingMode.Off, receiveShadows: true, gameObject.layer, cam);
            }
        }

        public static bool IsUrpShadowDistanceTooShort(out float currentDist)
        {
            currentDist = QualitySettings.shadowDistance;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                currentDist = urp.shadowDistance;
                return urp.shadowDistance < 35f;
            }
            return false;
        }

        public static void ConfigureOptimalUrpStadiumShadows(float targetShadowDistance = 95f, int cascades = 4)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset activeUrp)
            {
                activeUrp.shadowDistance = Mathf.Max(activeUrp.shadowDistance, targetShadowDistance);
                activeUrp.shadowCascadeCount = Mathf.Clamp(cascades, 1, 4);
            }

            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset qualityUrp)
            {
                qualityUrp.shadowDistance = Mathf.Max(qualityUrp.shadowDistance, targetShadowDistance);
                qualityUrp.shadowCascadeCount = Mathf.Clamp(cascades, 1, 4);
            }
        }
    }
}
