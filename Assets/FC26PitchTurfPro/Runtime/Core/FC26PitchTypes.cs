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

    [Serializable]
    public struct FC26RingSettings
    {
        [Header("Ring 0 - Hero Close-Up Carpet")]
        public int ring0GridSide;
        public float ring0CellSpacing;
        public float ring0OuterRadius;
        public float ring0WidthBoost;

        [Header("Ring 1 - Crisp Midfield Ring")]
        public bool enableRing1;
        public int ring1GridSide;
        public float ring1CellSpacing;
        public float ring1InnerRadius;
        public float ring1OuterRadius;
        public float ring1WidthBoost;

        [Header("Ring 2 - Wide Broadcast Ring")]
        public bool enableRing2;
        public int ring2GridSide;
        public float ring2CellSpacing;
        public float ring2InnerRadius;
        public float ring2OuterRadius;
        public float ring2WidthBoost;

        public int recommendedBladesPerPatch;

        public static FC26RingSettings FromPreset(FC26GrassQualityPreset preset)
        {
            // IMPORTANT: Ring1 InnerRadius + CrossfadeSpan EXACTLY matches Ring0 OuterRadius crossfade
            // so total full-height blade coverage across the Ring 0 -> Ring 1 boundary stays >= 100% with ZERO blurry dip!
            switch (preset)
            {
                case FC26GrassQualityPreset.Low_Mobile120FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 210,
                        ring0CellSpacing = 0.076f,
                        ring0OuterRadius = 7.8f,
                        ring0WidthBoost = 1.05f,

                        enableRing1 = true,
                        ring1GridSide = 280,
                        ring1CellSpacing = 0.145f,
                        ring1InnerRadius = 6.0f,
                        ring1OuterRadius = 20.0f,
                        ring1WidthBoost = 1.45f,

                        enableRing2 = false,
                        ring2GridSide = 200,
                        ring2CellSpacing = 0.28f,
                        ring2InnerRadius = 17.0f,
                        ring2OuterRadius = 32.0f,
                        ring2WidthBoost = 2.1f,

                        recommendedBladesPerPatch = 10
                    };

                case FC26GrassQualityPreset.Medium_Balanced60FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 264,
                        ring0CellSpacing = 0.064f,
                        ring0OuterRadius = 8.4f,
                        ring0WidthBoost = 1.02f,

                        enableRing1 = true,
                        ring1GridSide = 340,
                        ring1CellSpacing = 0.118f,
                        ring1InnerRadius = 6.4f,
                        ring1OuterRadius = 19.8f,
                        ring1WidthBoost = 1.38f,

                        enableRing2 = true,
                        ring2GridSide = 310,
                        ring2CellSpacing = 0.235f,
                        ring2InnerRadius = 16.5f,
                        ring2OuterRadius = 36.2f,
                        ring2WidthBoost = 2.15f,

                        recommendedBladesPerPatch = 12
                    };

                case FC26GrassQualityPreset.Ultra_FC26Cinema:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 400,
                        ring0CellSpacing = 0.050f,
                        ring0OuterRadius = 9.8f,
                        ring0WidthBoost = 1.00f,

                        enableRing1 = true,
                        ring1GridSide = 480,
                        ring1CellSpacing = 0.094f,
                        ring1InnerRadius = 7.5f,
                        ring1OuterRadius = 22.4f,
                        ring1WidthBoost = 1.32f,

                        enableRing2 = true,
                        ring2GridSide = 440,
                        ring2CellSpacing = 0.205f,
                        ring2InnerRadius = 18.8f,
                        ring2OuterRadius = 44.8f,
                        ring2WidthBoost = 2.10f,

                        recommendedBladesPerPatch = 15
                    };

                case FC26GrassQualityPreset.High_FC26Match:
                default:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 336,
                        ring0CellSpacing = 0.056f,
                        ring0OuterRadius = 9.2f,
                        ring0WidthBoost = 1.00f,

                        enableRing1 = true,
                        ring1GridSide = 416,
                        ring1CellSpacing = 0.104f,
                        ring1InnerRadius = 7.0f,
                        ring1OuterRadius = 21.4f,
                        ring1WidthBoost = 1.34f,

                        enableRing2 = true,
                        ring2GridSide = 392,
                        ring2CellSpacing = 0.220f,
                        ring2InnerRadius = 17.8f,
                        ring2OuterRadius = 42.8f,
                        ring2WidthBoost = 2.15f,

                        recommendedBladesPerPatch = 14
                    };
            }
        }
    }
}
