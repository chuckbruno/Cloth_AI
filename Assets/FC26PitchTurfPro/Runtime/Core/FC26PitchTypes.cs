using System;
using UnityEngine;

namespace FC26PitchTurfPro
{
    public enum FC26GrassQualityPreset
    {
        Low_Mobile120FPS = 0,
        Medium_Balanced60FPS = 1,
        High_FC26Match = 2,
        Ultra_FC26Cinema = 3,
        Custom = 4
    }

    public enum FC26MowingPattern
    {
        ClassicTransverseStripes = 0,
        PremierLeagueCheckered = 1,
        ChampionsConcentricRings = 2,
        DiagonalDiamond = 3
    }

    public enum FC26TurfColorTheme
    {
        FC26_EuropeanDaylight = 0,
        FC26_NightFloodlight = 1,
        WembleyAutumnLush = 2,
        CustomColors = 3
    }

    /// <summary>
    /// 3-Ring Camera-Following LOD Configuration with Coverage-Preserving Width Boost:
    /// - Ring 0 (Hero Macro): 0m ~ 7.5m ultra-dense micro-sod carpet (3,700 - 6,500 blades/m^2)
    /// - Ring 1 (Match Near): 5.5m ~ 19m dense match-cam turf
    /// - Ring 2 (Broadcast Mid): 15m ~ 44m wide-coverage transition into anisotropic base turf
    /// </summary>
    [Serializable]
    public struct FC26RingSettings
    {
        [Header("Ring 0 - Hero Close-Up Carpet")]
        public int ring0GridSide;
        public float ring0CellSpacing;
        public float ring0OuterRadius;
        public float ring0WidthBoost;

        [Header("Ring 1 - Match Near Ring")]
        public bool enableRing1;
        public int ring1GridSide;
        public float ring1CellSpacing;
        public float ring1InnerRadius;
        public float ring1OuterRadius;
        public float ring1WidthBoost;

        [Header("Ring 2 - Broadcast Transition Ring")]
        public bool enableRing2;
        public int ring2GridSide;
        public float ring2CellSpacing;
        public float ring2InnerRadius;
        public float ring2OuterRadius;
        public float ring2WidthBoost;

        public int recommendedBladesPerPatch;

        public static FC26RingSettings FromPreset(FC26GrassQualityPreset preset)
        {
            switch (preset)
            {
                case FC26GrassQualityPreset.Low_Mobile120FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 180,
                        ring0CellSpacing = 0.072f,
                        ring0OuterRadius = 6.4f,
                        ring0WidthBoost = 1.15f,

                        enableRing1 = true,
                        ring1GridSide = 220,
                        ring1CellSpacing = 0.175f,
                        ring1InnerRadius = 4.9f,
                        ring1OuterRadius = 19.2f,
                        ring1WidthBoost = 2.05f,

                        enableRing2 = false,
                        ring2GridSide = 180,
                        ring2CellSpacing = 0.30f,
                        ring2InnerRadius = 15.0f,
                        ring2OuterRadius = 28.0f,
                        ring2WidthBoost = 2.8f,

                        recommendedBladesPerPatch = 8
                    };

                case FC26GrassQualityPreset.Medium_Balanced60FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 216,
                        ring0CellSpacing = 0.060f,
                        ring0OuterRadius = 6.4f,
                        ring0WidthBoost = 1.08f,

                        enableRing1 = true,
                        ring1GridSide = 256,
                        ring1CellSpacing = 0.132f,
                        ring1InnerRadius = 4.9f,
                        ring1OuterRadius = 16.8f,
                        ring1WidthBoost = 1.80f,

                        enableRing2 = true,
                        ring2GridSide = 256,
                        ring2CellSpacing = 0.265f,
                        ring2InnerRadius = 13.4f,
                        ring2OuterRadius = 33.8f,
                        ring2WidthBoost = 2.85f,

                        recommendedBladesPerPatch = 9
                    };

                case FC26GrassQualityPreset.Ultra_FC26Cinema:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 348,
                        ring0CellSpacing = 0.043f,
                        ring0OuterRadius = 7.4f,
                        ring0WidthBoost = 1.00f,

                        enableRing1 = true,
                        ring1GridSide = 408,
                        ring1CellSpacing = 0.098f,
                        ring1InnerRadius = 5.6f,
                        ring1OuterRadius = 19.8f,
                        ring1WidthBoost = 1.68f,

                        enableRing2 = true,
                        ring2GridSide = 416,
                        ring2CellSpacing = 0.220f,
                        ring2InnerRadius = 15.8f,
                        ring2OuterRadius = 45.5f,
                        ring2WidthBoost = 2.75f,

                        recommendedBladesPerPatch = 12
                    };

                case FC26GrassQualityPreset.High_FC26Match:
                default:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 272,
                        ring0CellSpacing = 0.052f,
                        ring0OuterRadius = 7.0f,
                        ring0WidthBoost = 1.04f,

                        enableRing1 = true,
                        ring1GridSide = 324,
                        ring1CellSpacing = 0.114f,
                        ring1InnerRadius = 5.3f,
                        ring1OuterRadius = 18.4f,
                        ring1WidthBoost = 1.75f,

                        enableRing2 = true,
                        ring2GridSide = 336,
                        ring2CellSpacing = 0.248f,
                        ring2InnerRadius = 14.7f,
                        ring2OuterRadius = 41.5f,
                        ring2WidthBoost = 2.85f,

                        recommendedBladesPerPatch = 10
                    };
            }
        }
    }
}
