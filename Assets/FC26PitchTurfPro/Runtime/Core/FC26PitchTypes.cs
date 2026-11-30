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

        [Header("Ring 1 - Match Midfield Ring")]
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
            switch (preset)
            {
                case FC26GrassQualityPreset.Low_Mobile120FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 200,
                        ring0CellSpacing = 0.080f,
                        ring0OuterRadius = 7.8f,
                        ring0WidthBoost = 1.15f,

                        enableRing1 = true,
                        ring1GridSide = 240,
                        ring1CellSpacing = 0.195f,
                        ring1InnerRadius = 5.8f,
                        ring1OuterRadius = 23.0f,
                        ring1WidthBoost = 2.15f,

                        enableRing2 = false,
                        ring2GridSide = 200,
                        ring2CellSpacing = 0.32f,
                        ring2InnerRadius = 18.0f,
                        ring2OuterRadius = 32.0f,
                        ring2WidthBoost = 3.0f,

                        recommendedBladesPerPatch = 10
                    };

                case FC26GrassQualityPreset.Medium_Balanced60FPS:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 248,
                        ring0CellSpacing = 0.068f,
                        ring0OuterRadius = 8.4f,
                        ring0WidthBoost = 1.10f,

                        enableRing1 = true,
                        ring1GridSide = 290,
                        ring1CellSpacing = 0.150f,
                        ring1InnerRadius = 6.2f,
                        ring1OuterRadius = 21.5f,
                        ring1WidthBoost = 1.90f,

                        enableRing2 = true,
                        ring2GridSide = 290,
                        ring2CellSpacing = 0.295f,
                        ring2InnerRadius = 16.5f,
                        ring2OuterRadius = 42.5f,
                        ring2WidthBoost = 3.05f,

                        recommendedBladesPerPatch = 12
                    };

                case FC26GrassQualityPreset.Ultra_FC26Cinema:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 380,
                        ring0CellSpacing = 0.052f,
                        ring0OuterRadius = 9.8f,
                        ring0WidthBoost = 1.05f,

                        enableRing1 = true,
                        ring1GridSide = 430,
                        ring1CellSpacing = 0.122f,
                        ring1InnerRadius = 7.2f,
                        ring1OuterRadius = 26.2f,
                        ring1WidthBoost = 1.85f,

                        enableRing2 = true,
                        ring2GridSide = 440,
                        ring2CellSpacing = 0.258f,
                        ring2InnerRadius = 19.8f,
                        ring2OuterRadius = 56.5f,
                        ring2WidthBoost = 3.05f,

                        recommendedBladesPerPatch = 15
                    };

                case FC26GrassQualityPreset.High_FC26Match:
                default:
                    return new FC26RingSettings
                    {
                        ring0GridSide = 316,
                        ring0CellSpacing = 0.058f,
                        ring0OuterRadius = 9.1f,
                        ring0WidthBoost = 1.08f,

                        enableRing1 = true,
                        ring1GridSide = 368,
                        ring1CellSpacing = 0.134f,
                        ring1InnerRadius = 6.7f,
                        ring1OuterRadius = 24.6f,
                        ring1WidthBoost = 1.90f,

                        enableRing2 = true,
                        ring2GridSide = 384,
                        ring2CellSpacing = 0.275f,
                        ring2InnerRadius = 18.6f,
                        ring2OuterRadius = 52.5f,
                        ring2WidthBoost = 3.10f,

                        recommendedBladesPerPatch = 14
                    };
            }
        }
    }
}
