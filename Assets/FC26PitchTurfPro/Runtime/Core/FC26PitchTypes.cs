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
        public int nearGridSide;
        public float nearCellSpacing;
        public float nearOuterRadius;

        public bool enableMidRing;
        public int midGridSide;
        public float midCellSpacing;
        public float midInnerRadius;
        public float midOuterRadius;

        public static FC26RingSettings FromPreset(FC26GrassQualityPreset preset)
        {
            switch (preset)
            {
                case FC26GrassQualityPreset.Low_Mobile120FPS:
                    return new FC26RingSettings
                    {
                        nearGridSide = 160,
                        nearCellSpacing = 0.145f,
                        nearOuterRadius = 11.2f,
                        enableMidRing = false,
                        midGridSide = 120,
                        midCellSpacing = 0.28f,
                        midInnerRadius = 9.0f,
                        midOuterRadius = 18.0f
                    };

                case FC26GrassQualityPreset.Medium_Balanced60FPS:
                    return new FC26RingSettings
                    {
                        nearGridSide = 210,
                        nearCellSpacing = 0.108f,
                        nearOuterRadius = 11.2f,
                        enableMidRing = true,
                        midGridSide = 210,
                        midCellSpacing = 0.25f,
                        midInnerRadius = 9.0f,
                        midOuterRadius = 26.0f
                    };

                case FC26GrassQualityPreset.Ultra_FC26Cinema:
                    return new FC26RingSettings
                    {
                        nearGridSide = 340,
                        nearCellSpacing = 0.078f,
                        nearOuterRadius = 13.2f,
                        enableMidRing = true,
                        midGridSide = 320,
                        midCellSpacing = 0.22f,
                        midInnerRadius = 10.4f,
                        midOuterRadius = 35.0f
                    };

                case FC26GrassQualityPreset.High_FC26Match:
                default:
                    return new FC26RingSettings
                    {
                        nearGridSide = 264,
                        nearCellSpacing = 0.092f,
                        nearOuterRadius = 12.1f,
                        enableMidRing = true,
                        midGridSide = 264,
                        midCellSpacing = 0.235f,
                        midInnerRadius = 9.6f,
                        midOuterRadius = 30.8f
                    };
            }
        }
    }
}
