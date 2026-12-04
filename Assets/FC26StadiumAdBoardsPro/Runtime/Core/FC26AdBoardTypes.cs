using System;
using UnityEngine;

namespace FC26StadiumAdBoardsPro
{
    public enum FC26AdBoardPerimeterLayout
    {
        Full360StadiumLoop = 0,
        ThreeSidedBroadcast_OpenSouth = 1,
        DoubleRowPremierLeague = 2
    }

    public enum FC26LEDTransitionStyle
    {
        AutoDirectorCycle = 0,
        VerticalTrivisionBlinds = 1,
        HorizontalVenetianBlinds = 2,
        VerticalDrumRollScroll = 3,
        HorizontalPushScroll = 4,
        InterleavedShutterSlide = 5,
        StadiumWaveWipe = 6,
        LockedSingleSponsor = 7
    }

    public enum FC26LEDPixelPitchPreset
    {
        P6_UltraFine_140px = 0,
        P8_StadiumStandard_112px = 1,
        P10_ClassicOutdoor_84px = 2
    }

    [Serializable]
    public struct FC26AdBoardDimensions
    {
        [Range(0.65f, 1.40f)] public float boardHeight;
        [Range(0.80f, 3.20f)] public float cabinetModuleLength;
        [Range(0.0f, 18.0f)]  public float backwardTiltDegrees;
        [Range(2.5f, 10.0f)]  public float touchlineOffsetFromLine;
        [Range(3.5f, 12.0f)]  public float goalLineOffsetFromLine;
        [Range(1.2f, 5.0f)]   public float cornerBevelLength;
        [Range(4.0f, 16.0f)]  public float bannerRepeatLength;

        public static FC26AdBoardDimensions DefaultFIFA => new FC26AdBoardDimensions
        {
            boardHeight = 0.98f,
            cabinetModuleLength = 2.60f,
            backwardTiltDegrees = 7.5f,
            touchlineOffsetFromLine = 4.60f,
            goalLineOffsetFromLine = 5.20f,
            cornerBevelLength = 2.80f,
            bannerRepeatLength = 10.40f
        };
    }
}
