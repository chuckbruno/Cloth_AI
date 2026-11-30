using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FC26PitchTurfPro
{
    /// <summary>
    /// Master controller for an EA Sports FC 26 style FIFA 11v11 Soccer Pitch & Hybrid 3D Grass System.
    /// - Builds and manages the standard 105m x 68m FIFA pitch ground + physics collider + chalk lines.
    /// - Renders GPU-instanced, world-grid-snapped, frustum-culled 3D grass blades around active cameras
    ///   using zero per-frame CPU allocations (1-2 DrawCalls total).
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
        // 1. Custom Asset Slots (预留草模型与贴图槽位 — 留空自动使用高精度程序化草)
        // =====================================================================
        [Header("1. Custom Grass Model & Texture Slots (Optional)")]
        [Tooltip("留空自动使用内置FC26修剪草簇模型；也可拖入你自己的草叶/草簇 Mesh (.fbx)。")]
        public Mesh customGrassBladeMesh;

        [Tooltip("草叶颜色与透明通道贴图 (RGB=颜色, A=Alpha裁剪)。留空则使用程序化叶脉着色。")]
        public Texture2D customGrassBladeAlbedoAlpha;

        [Range(0.05f, 0.9f)]
        [Tooltip("使用自定义草叶贴图时的 Alpha 裁剪阈值。")]
        public float customBladeAlphaCutoff = 0.35f;

        [Tooltip("可选：自定义草叶法线贴图。")]
        public Texture2D customGrassBladeNormal;

        [Tooltip("可选：球场基底草皮颜色贴图 (Tileable)。留空则使用程序化草皮纤维细节。")]
        public Texture2D customGroundAlbedo;

        [Tooltip("可选：球场基底草皮法线贴图 (Tileable)。")]
        public Texture2D customGroundNormal;

        [Tooltip("可选：球场基底 Roughness(R) / AO(G) 贴图。")]
        public Texture2D customGroundMaskAO;

        [Tooltip("可选：自定义球场徽章或割草图案遮罩 (R通道)。")]
        public Texture2D customPatternMask;

        [Range(0.2f, 5.0f)]
        public float customGroundTiling = 1.25f;

        // =====================================================================
        // 2. Performance & LOD Quality Preset (性能与草地密度档位)
        // =====================================================================
        [Header("2. Performance & Grass Density Tier")]
        [Tooltip("兼顾帧率与画质的预设档位：High_FC26Match 为推荐比赛默认档，Ultra 适合特写回放。")]
        public FC26GrassQualityPreset qualityPreset = FC26GrassQualityPreset.High_FC26Match;

        [Tooltip("是否启用 3D 立体草叶渲染。")]
        public bool enable3DGrassBlades = true;

        [Tooltip("GPU 顶点着色器视锥裁剪（强烈建议开启，可剔除镜头后方 >60% 草叶，大幅提升帧率）。")]
        public bool enableGpuFrustumCulling = true;

        [Tooltip("是否让 3D 草叶自身也投射阴影（默认关闭以保证高帧率；草叶始终会【接收】球门/球/球员阴影！超近景特写可按需开启）。")]
        public bool castGrassBladeShadows = false;

        [Range(1, 5)]
        [Tooltip("内置程序化草簇包含的弯曲草叶数量（推荐 3 片/簇，兼顾浓密感与极低顶点数）。")]
        public int proceduralBladesPerTuft = 3;

        [Tooltip("当 Quality Preset 设为 Custom 时生效的自定义双环密度参数。")]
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

        public Color lushLightGreen = new Color(0.165f, 0.405f, 0.125f, 1f);
        public Color lushDarkGreen = new Color(0.118f, 0.325f, 0.095f, 1f);
        public Color rootSoilColor = new Color(0.062f, 0.095f, 0.042f, 1f);
        public Color chlorophyllTipTint = new Color(0.31f, 0.53f, 0.165f, 1f);

        [Header("5. 3D Grass Blade Physical Profile & Wind")]
        [Range(0.018f, 0.085f)]
        [Tooltip("球场修剪草叶高度（真实顶级球场约 0.028m - 0.038m）。")]
        public float bladeHeight = 0.036f;

        [Range(0.5f, 2.5f)]
        public float bladeWidthMultiplier = 1.05f;

        [Range(0.0f, 0.7f)]
        public float mowingPhysicalLean = 0.32f;

        [Range(0.0f, 0.7f)]
        public float naturalBladeCurve = 0.24f;

        [Range(0.0f, 0.95f)]
        [Tooltip("草根自阴影环境光遮蔽 (Root AO)，让草皮在阴影和阳光下都有深邃立体感。")]
        public float rootAmbientOcclusion = 0.64f;

        [Range(0.0f, 1.4f)]
        [Tooltip("逆光叶绿素次表面透光强度 (Subsurface Scattering)。")]
        public float subsurfaceScattering = 0.68f;

        [Range(0.05f, 0.8f)]
        public float specularSmoothness = 0.36f;

        [Range(0.0f, 1.0f)]
        [Tooltip("球门区与点球点的真实踩踏磨损强度。")]
        public float matchWearIntensity = 0.25f;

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

        private Mesh _proceduralTuftMesh;
        private int _builtTuftBladeCount = -1;
        private Material _nearRingGrassMat;
        private Material _midRingGrassMat;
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
        private static readonly int PropEnableFrustumCull = Shader.PropertyToID("_EnableShaderFrustumCull");

        public FC26RingSettings ActiveRingSettings =>
            qualityPreset == FC26GrassQualityPreset.Custom
                ? customRingSettings
                : FC26RingSettings.FromPreset(qualityPreset);

        public Mesh ActiveGrassMesh => customGrassBladeMesh != null ? customGrassBladeMesh : EnsureProceduralTuftMesh();

        public int TotalSubmittedInstances
        {
            get
            {
                if (!enable3DGrassBlades) return 0;
                var r = ActiveRingSettings;
                int count = r.nearGridSide * r.nearGridSide;
                if (r.enableMidRing) count += r.midGridSide * r.midGridSide;
                return count;
            }
        }

        private void OnEnable()
        {
            ApplyColorThemeIfPreset();
            RebuildPitchGroundIfNeeded();
            EnsureGrassRingMaterials();
            SyncAllMaterialProperties();

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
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
            if (_proceduralTuftMesh != null)
            {
                if (Application.isPlaying) Destroy(_proceduralTuftMesh);
                else DestroyImmediate(_proceduralTuftMesh);
                _proceduralTuftMesh = null;
            }
        }

        private void OnValidate()
        {
            ApplyColorThemeIfPreset();
            if (_builtTuftBladeCount != proceduralBladesPerTuft)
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
                    lushLightGreen = new Color(0.165f, 0.408f, 0.122f, 1f);
                    lushDarkGreen = new Color(0.116f, 0.326f, 0.092f, 1f);
                    rootSoilColor = new Color(0.058f, 0.092f, 0.040f, 1f);
                    chlorophyllTipTint = new Color(0.32f, 0.54f, 0.165f, 1f);
                    break;

                case FC26TurfColorTheme.FC26_NightFloodlight:
                    lushLightGreen = new Color(0.135f, 0.385f, 0.135f, 1f);
                    lushDarkGreen = new Color(0.092f, 0.295f, 0.098f, 1f);
                    rootSoilColor = new Color(0.045f, 0.078f, 0.038f, 1f);
                    chlorophyllTipTint = new Color(0.26f, 0.50f, 0.18f, 1f);
                    break;

                case FC26TurfColorTheme.WembleyAutumnLush:
                    lushLightGreen = new Color(0.185f, 0.390f, 0.115f, 1f);
                    lushDarkGreen = new Color(0.132f, 0.308f, 0.085f, 1f);
                    rootSoilColor = new Color(0.072f, 0.082f, 0.042f, 1f);
                    chlorophyllTipTint = new Color(0.35f, 0.51f, 0.15f, 1f);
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

        private Mesh EnsureProceduralTuftMesh()
        {
            if (_proceduralTuftMesh == null || _builtTuftBladeCount != proceduralBladesPerTuft)
            {
                RebuildProceduralTuftMesh();
            }
            return _proceduralTuftMesh;
        }

        public void RebuildProceduralTuftMesh()
        {
            if (_proceduralTuftMesh != null)
            {
                if (Application.isPlaying) Destroy(_proceduralTuftMesh);
                else DestroyImmediate(_proceduralTuftMesh);
            }
            _proceduralTuftMesh = ProceduralPitchAndTuftMeshBuilder.BuildGrassTuftMesh(proceduralBladesPerTuft, 3, 0.165f);
            _builtTuftBladeCount = proceduralBladesPerTuft;
        }

        private void EnsureGrassRingMaterials()
        {
            Shader bladeShader = Shader.Find(GrassBladeShaderName);
            if (bladeShader == null) return;

            if (_nearRingGrassMat == null || _nearRingGrassMat.shader != bladeShader)
            {
                _nearRingGrassMat = new Material(bladeShader)
                {
                    name = "M_FC26_GrassBlades_NearRing",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (_midRingGrassMat == null || _midRingGrassMat.shader != bladeShader)
            {
                _midRingGrassMat = new Material(bladeShader)
                {
                    name = "M_FC26_GrassBlades_MidRing",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
        }

        private void CleanupRuntimeMaterials()
        {
            if (_nearRingGrassMat != null)
            {
                if (Application.isPlaying) Destroy(_nearRingGrassMat);
                else DestroyImmediate(_nearRingGrassMat);
                _nearRingGrassMat = null;
            }
            if (_midRingGrassMat != null)
            {
                if (Application.isPlaying) Destroy(_midRingGrassMat);
                else DestroyImmediate(_midRingGrassMat);
                _midRingGrassMat = null;
            }
        }

        public void SyncAllMaterialProperties()
        {
            EnsureGrassRingMaterials();

            if (sharedGroundMaterial != null)
            {
                ApplySurfaceMaterialProperties(sharedGroundMaterial);
            }

            Mesh activeBladeMesh = ActiveGrassMesh;
            Bounds meshBounds = activeBladeMesh != null ? activeBladeMesh.bounds : new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
            float refHeight = Mathf.Max(0.001f, meshBounds.size.y);
            float minY = meshBounds.min.y;

            FC26RingSettings rings = ActiveRingSettings;

            if (_nearRingGrassMat != null)
            {
                ApplyBladeMaterialCommon(_nearRingGrassMat, refHeight, minY);
                _nearRingGrassMat.SetInt(PropRingGridSide, Mathf.Max(8, rings.nearGridSide));
                _nearRingGrassMat.SetFloat(PropRingCellSpacing, Mathf.Max(0.03f, rings.nearCellSpacing));
                _nearRingGrassMat.SetFloat(PropRingInnerRadius, 0f);
                _nearRingGrassMat.SetFloat(PropRingOuterRadius, Mathf.Max(2f, rings.nearOuterRadius));
            }

            if (_midRingGrassMat != null)
            {
                ApplyBladeMaterialCommon(_midRingGrassMat, refHeight, minY);
                _midRingGrassMat.SetInt(PropRingGridSide, Mathf.Max(8, rings.midGridSide));
                _midRingGrassMat.SetFloat(PropRingCellSpacing, Mathf.Max(0.05f, rings.midCellSpacing));
                _midRingGrassMat.SetFloat(PropRingInnerRadius, Mathf.Max(0f, rings.midInnerRadius));
                _midRingGrassMat.SetFloat(PropRingOuterRadius, Mathf.Max(rings.midInnerRadius + 2f, rings.midOuterRadius));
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
            mat.SetFloat("_SpecSmoothness", specularSmoothness * 0.9f);
            mat.SetFloat("_SubsurfaceScatter", subsurfaceScattering * 0.55f);
            mat.SetFloat("_WearIntensity", matchWearIntensity);
        }

        private void ApplyBladeMaterialCommon(Material mat, float refHeight, float minY)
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

            // 1. Custom manually assigned trample targets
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

            // 2. Auto-detect soccer balls in scene (throttled scan so zero per-frame overhead)
            if (autoTrackSoccerBalls && count < 8)
            {
                float now = Application.isPlaying ? Time.unscaledTime : (float) (System.Environment.TickCount & 0x7FFFFFFF) * 0.001f;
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
            if (bladeMesh == null || _nearRingGrassMat == null) return;

            UpdateGlobalPitchAndTrampleUniforms();

            // Compute camera cone half-angle cosine (diagonal FOV + generous 14 deg safety margin)
            float vFovRad = cam.fieldOfView * Mathf.Deg2Rad;
            float hFovRad = 2f * Mathf.Atan(Mathf.Tan(vFovRad * 0.5f) * Mathf.Max(1f, cam.aspect));
            float halfDiagRad = 0.5f * Mathf.Sqrt(vFovRad * vFovRad + hFovRad * hFovRad) + 14f * Mathf.Deg2Rad;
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

            // Submit Ring 0: High-Density Hero Grass Ring (1 Draw Call)
            _nearRingGrassMat.SetVector(PropRenderCamPos, camPos4);
            _nearRingGrassMat.SetVector(PropRenderCamFwd, camFwd4);
            _nearRingGrassMat.SetFloat(PropFrustumMinCos, minCos);

            int nearCount = Mathf.Max(8, rings.nearGridSide) * Mathf.Max(8, rings.nearGridSide);
            Graphics.DrawMeshInstancedProcedural(
                bladeMesh, 0, _nearRingGrassMat, pitchWorldBounds, nearCount,
                null, shadowMode, receiveShadows: true, gameObject.layer, cam);

            // Submit Ring 1: Mid-Range Broadcast Transition Ring (1 Draw Call)
            if (rings.enableMidRing && _midRingGrassMat != null)
            {
                _midRingGrassMat.SetVector(PropRenderCamPos, camPos4);
                _midRingGrassMat.SetVector(PropRenderCamFwd, camFwd4);
                _midRingGrassMat.SetFloat(PropFrustumMinCos, minCos);

                int midCount = Mathf.Max(8, rings.midGridSide) * Mathf.Max(8, rings.midGridSide);
                Graphics.DrawMeshInstancedProcedural(
                    bladeMesh, 0, _midRingGrassMat, pitchWorldBounds, midCount,
                    null, ShadowCastingMode.Off, receiveShadows: true, gameObject.layer, cam);
            }
        }

        /// <summary>
        /// Checks if the active URP RenderPipelineAsset has an overly short Shadow Distance (e.g. 1m-10m)
        /// which would clip shadows on a 105m x 68m stadium pitch.
        /// </summary>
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
