using System;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EmiratesStadiumPBR
{
    /// <summary>
    /// Runtime and Inspector Day/Night lighting switcher for Emirates Stadium (Unity URP).
    /// Press 'L' at runtime or use the Inspector context menu to toggle between Day and Night modes.
    /// </summary>
    [ExecuteAlways]
    public class EmiratesLightingSwitcher : MonoBehaviour
    {
        public enum LightingMode
        {
            Day,
            Night
        }

        [Serializable]
        public struct LightingPreset
        {
            [Header("Main Directional Light")]
            public Color sunColor;
            [Min(0f)] public float sunIntensity;
            public Vector3 sunEulerAngles;

            [Header("Ambient & Environment")]
            [Range(0f, 3f)] public float ambientIntensity;
            public Color ambientSkyColor;
            public Color ambientEquatorColor;
            public Color ambientGroundColor;

            [Header("Emissive Material Multipliers (HDR)")]
            [Min(0f)] public float floodlightsEmission;
            [Min(0f)] public float ledRibbonEmission;
            [Min(0f)] public float scoreboardEmission;
            [Min(0f)] public float tunnelDarkEmission;
        }

        [Header("Mode & Input")]
        [SerializeField] private LightingMode currentMode = LightingMode.Day;
        [SerializeField] private bool enableKeyboardShortcut = true;

        [Header("Scene Lights")]
        [Tooltip("Main directional sun/moon light in the scene.")]
        [SerializeField] private Light mainDirectionalLight;

        [Tooltip("Optional parent GameObject containing all night canopy floodlights/spotlights.")]
        [SerializeField] private GameObject nightCanopyLightsRoot;

        [Tooltip("Optional explicit list of night canopy spotlights/point lights.")]
        [SerializeField] private Light[] nightCanopyLights;

        [Header("Emissive Materials")]
        [SerializeField] private Material matFloodlights;
        [SerializeField] private Material matLedRibbon;
        [SerializeField] private Material matScoreboard;
        [SerializeField] private Material matTunnelDark;

        [Header("Day Preset")]
        [SerializeField] private LightingPreset dayPreset = new LightingPreset
        {
            sunColor = new Color(1.0f, 0.96f, 0.89f, 1f),
            sunIntensity = 1.45f,
            sunEulerAngles = new Vector3(46f, -35f, 0f),
            ambientIntensity = 1.05f,
            ambientSkyColor = new Color(0.56f, 0.72f, 0.90f, 1f),
            ambientEquatorColor = new Color(0.68f, 0.72f, 0.76f, 1f),
            ambientGroundColor = new Color(0.28f, 0.30f, 0.27f, 1f),
            floodlightsEmission = 0.25f,
            ledRibbonEmission = 1.15f,
            scoreboardEmission = 1.35f,
            tunnelDarkEmission = 0.15f
        };

        [Header("Night Preset")]
        [SerializeField] private LightingPreset nightPreset = new LightingPreset
        {
            sunColor = new Color(0.55f, 0.68f, 0.92f, 1f),
            sunIntensity = 0.22f,
            sunEulerAngles = new Vector3(32f, 145f, 0f),
            ambientIntensity = 0.32f,
            ambientSkyColor = new Color(0.06f, 0.09f, 0.16f, 1f),
            ambientEquatorColor = new Color(0.09f, 0.11f, 0.16f, 1f),
            ambientGroundColor = new Color(0.04f, 0.04f, 0.05f, 1f),
            floodlightsEmission = 6.50f,
            ledRibbonEmission = 2.60f,
            scoreboardEmission = 2.80f,
            tunnelDarkEmission = 0.65f
        };

        // -------------------------------------------------------------------------
        // Baked Lightmap / Additive Lighting Scene Extension Hooks (Reserved)
        // -------------------------------------------------------------------------
        // Uncomment and assign your baked assets after baking separate Day & Night
        // lighting setups in Unity URP:
        //
        // [Header("Optional Baked Lightmap Swap")]
        // [SerializeField] private Texture2D[] dayLightmapColor;
        // [SerializeField] private Texture2D[] dayLightmapDir;
        // [SerializeField] private Texture2D[] nightLightmapColor;
        // [SerializeField] private Texture2D[] nightLightmapDir;
        //
        // [Header("Optional Additive Lighting Scenes")]
        // [SerializeField] private string dayLightingSceneName = "Emirates_Lighting_Day";
        // [SerializeField] private string nightLightingSceneName = "Emirates_Lighting_Night";
        //
        // Example LightmapData swap implementation:
        // private void ApplyBakedLightmaps(Texture2D[] colorMaps, Texture2D[] dirMaps)
        // {
        //     if (colorMaps == null || colorMaps.Length == 0) return;
        //     LightmapData[] data = new LightmapData[colorMaps.Length];
        //     for (int i = 0; i < colorMaps.Length; i++)
        //     {
        //         data[i] = new LightmapData
        //         {
        //             lightmapColor = colorMaps[i],
        //             lightmapDir = (dirMaps != null && i < dirMaps.Length) ? dirMaps[i] : null
        //         };
        //     }
        //     LightmapSettings.lightmaps = data;
        // }
        //
        // Example Additive Scene switch:
        // SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive);
        // SceneManager.UnloadSceneAsync(previousSceneName);
        // -------------------------------------------------------------------------

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color FloodlightBaseTint = new Color(1.0f, 0.97f, 0.90f, 1f);
        private static readonly Color TunnelBaseTint = new Color(0.35f, 0.30f, 0.25f, 1f);

        public LightingMode CurrentMode => currentMode;

        private void OnEnable()
        {
            ApplyMode(currentMode);
        }

        private void OnValidate()
        {
            ApplyMode(currentMode);
        }

        private void Update()
        {
            if (!Application.isPlaying || !enableKeyboardShortcut)
                return;

            if (WasToggleKeyPressed())
            {
                ToggleLightingMode();
            }
        }

        [ContextMenu("Toggle Day / Night")]
        public void ToggleLightingMode()
        {
            currentMode = currentMode == LightingMode.Day ? LightingMode.Night : LightingMode.Day;
            ApplyMode(currentMode);
        }

        [ContextMenu("Switch To Day")]
        public void SwitchToDay()
        {
            currentMode = LightingMode.Day;
            ApplyMode(currentMode);
        }

        [ContextMenu("Switch To Night")]
        public void SwitchToNight()
        {
            currentMode = LightingMode.Night;
            ApplyMode(currentMode);
        }

        public void ApplyMode(LightingMode mode)
        {
            currentMode = mode;
            bool isNight = mode == LightingMode.Night;
            LightingPreset preset = isNight ? nightPreset : dayPreset;

            // 1. Main directional light
            if (mainDirectionalLight != null)
            {
                mainDirectionalLight.color = preset.sunColor;
                mainDirectionalLight.intensity = preset.sunIntensity;
                mainDirectionalLight.transform.rotation = Quaternion.Euler(preset.sunEulerAngles);
            }

            // 2. Ambient environment lighting
            RenderSettings.ambientIntensity = preset.ambientIntensity;
            if (RenderSettings.ambientMode == AmbientMode.Trilight)
            {
                RenderSettings.ambientSkyColor = preset.ambientSkyColor;
                RenderSettings.ambientEquatorColor = preset.ambientEquatorColor;
                RenderSettings.ambientGroundColor = preset.ambientGroundColor;
            }
            else if (RenderSettings.ambientMode == AmbientMode.Flat)
            {
                RenderSettings.ambientLight = preset.ambientSkyColor;
            }

            // 3. Night canopy spotlights / floodlight rig
            if (nightCanopyLightsRoot != null && nightCanopyLightsRoot.activeSelf != isNight)
            {
                nightCanopyLightsRoot.SetActive(isNight);
            }

            if (nightCanopyLights != null)
            {
                for (int i = 0; i < nightCanopyLights.Length; i++)
                {
                    if (nightCanopyLights[i] != null)
                    {
                        nightCanopyLights[i].enabled = isNight;
                    }
                }
            }

            // 4. Emissive stadium materials
            SetMaterialEmission(matFloodlights, FloodlightBaseTint, preset.floodlightsEmission);
            SetMaterialEmission(matLedRibbon, Color.white, preset.ledRibbonEmission);
            SetMaterialEmission(matScoreboard, Color.white, preset.scoreboardEmission);
            SetMaterialEmission(matTunnelDark, TunnelBaseTint, preset.tunnelDarkEmission);
        }

        private static void SetMaterialEmission(Material mat, Color baseTint, float intensity)
        {
            if (mat == null)
                return;

            if (intensity > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, baseTint.linear * intensity);
            }
            else
            {
                mat.SetColor(EmissionColorId, Color.black);
                mat.DisableKeyword("_EMISSION");
            }
        }

        private static bool WasToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.L))
                return true;
#endif
            return false;
        }
    }
}
