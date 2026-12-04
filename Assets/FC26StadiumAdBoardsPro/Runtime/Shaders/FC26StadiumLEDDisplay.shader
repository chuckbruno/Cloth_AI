Shader "FC26StadiumAdBoardsPro/FC26StadiumLEDDisplay"
{
    Properties
    {
        [Header(Sponsor Banner Atlas and Custom Video Texture)]
        _SponsorAtlas ("BuiltIn 6Row Sponsor Atlas (RGBA FX)", 2D) = "white" {}
        _AtlasRowCount ("Atlas Banner Row Count", Float) = 6.0
        _CustomBannerMap ("Custom Sponsor Texture or Video RT", 2D) = "white" {}
        [Toggle] _UseCustomBanner ("Use Custom Banner or Video Texture", Float) = 0

        [Header(Explicit Timing Control in Seconds and Transitions)]
        _ScrollSpeed ("Horizontal Flow Speed (Slow Readable = 0.038)", Range(-0.5, 0.5)) = 0.038
        _ScrollDuration ("Horizontal Scroll Duration (Seconds)", Range(0.0, 30.0)) = 4.2
        _StaticHoldDuration ("Static Hold Duration (Seconds, 0 = Always Flow)", Range(0.0, 20.0)) = 0.0
        _TransitionDuration ("Transition Wipe Duration (Seconds)", Range(0.4, 4.0)) = 1.35
        _TransitionStyle ("Transition Style (0=AutoSequence,1..6=Wipes,7=Locked)", Int) = 0
        _LockedBannerIndex ("Locked Banner Row Index (0 to 5)", Int) = 0
        _IntraFXIntensity ("Chevron Chase and Headline Sheen FX", Range(0.0, 1.5)) = 0.85
        _SheenSweepSpeed ("Broadcast Light Sweep Speed", Range(0.0, 3.0)) = 0.35
        _SheenSweepIntensity ("Broadcast Light Sweep Boost", Range(0.0, 0.8)) = 0.14

        [Header(SMD RGB Diode Matrix and Louver Optics)]
        _EmissionNits ("LED Luminance Gain (Daylight Punch)", Range(0.3, 4.0)) = 1.38
        _DisplayContrast ("LED Color Contrast", Range(0.7, 1.6)) = 1.08
        _PixelsPerHeight ("Vertical LED Pixel Pitch Count", Range(48.0, 220.0)) = 112.0
        _DiodeSharpness ("CloseUp RGB Diode Definition", Range(0.0, 1.0)) = 0.88
        _LouverDarkness ("Horizontal Sun Louver Contrast", Range(0.0, 1.0)) = 0.65
        _ModuleVariance ("Subtle LED Module Calibration Variance", Range(0.0, 0.08)) = 0.026
        _CabinetSeamWidth ("Optional Cabinet Seam Width (0 = Seamless)", Range(0.0, 0.02)) = 0.0
        _ViewAngleFalloff ("Off Axis Viewing Falloff", Range(0.0, 1.5)) = 0.42
        _ShutterScanline ("Camera Shutter Refresh Band", Range(0.0, 0.25)) = 0.035
        _HousingRoughness ("Black Louver Mask Roughness", Range(0.15, 0.95)) = 0.46
        _HousingTint ("Black Louver Mask Albedo", Color) = (0.024, 0.027, 0.032, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LEDVert
            #pragma fragment LEDFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SponsorAtlas);    SAMPLER(sampler_SponsorAtlas);
            TEXTURE2D(_CustomBannerMap); SAMPLER(sampler_CustomBannerMap);

            float _FC26_LED_UseCustomTime;
            float _FC26_LED_CustomTimeSeconds;

            CBUFFER_START(UnityPerMaterial)
                half4 _HousingTint;
                float _AtlasRowCount;
                float _UseCustomBanner;

                float _ScrollSpeed;
                float _ScrollDuration;
                float _StaticHoldDuration;
                float _TransitionDuration;
                int   _TransitionStyle;
                int   _LockedBannerIndex;
                float _IntraFXIntensity;
                float _SheenSweepSpeed;
                float _SheenSweepIntensity;

                float _EmissionNits;
                float _DisplayContrast;
                float _PixelsPerHeight;
                float _DiodeSharpness;
                float _LouverDarkness;
                float _ModuleVariance;
                float _CabinetSeamWidth;
                float _ViewAngleFalloff;
                float _ShutterScanline;
                float _HousingRoughness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1; // x = cabinetLocalU [0..1], y = perimeterProgress01 [0..1]
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 tangentWS  : TEXCOORD2;
                float4 uvPack     : TEXCOORD3; // xy = ribbonUV, z = cabinetLocalU, w = perimeterProgress01
                float  fogFactor  : TEXCOORD4;
            };

            float GetLEDTime()
            {
                return (_FC26_LED_UseCustomTime > 0.5) ? _FC26_LED_CustomTimeSeconds : _Time.y;
            }

            float LEDHash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float SmoothEase01(float x)
            {
                float s = saturate(x);
                return s * s * (3.0 - 2.0 * s);
            }

            Varyings LEDVert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = normInputs.normalWS;
                o.tangentWS = normInputs.tangentWS;
                o.uvPack = float4(input.uv, input.uv1);
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            // =====================================================================
            // Explicit User-Controlled Scroll & Optional Hold Timing (in Seconds!)
            // - When _StaticHoldDuration <= 0.01 (default): calm, uninterrupted
            //   continuous horizontal flow (globalTime * _ScrollSpeed) across all
            //   transitions — zero sudden speed changes or rushed whip-steps!
            // - When _StaticHoldDuration > 0.01: flows calmly for _ScrollDuration
            //   seconds, smoothly decelerates (C1 continuous quadratic brake) to a
            //   stationary hold for _StaticHoldDuration seconds, then wipes to next!
            // =====================================================================
            float EvalBannerScrollOffset(
                float globalTime,
                float ageSeconds,
                float scrollDur,
                float holdDur,
                float speed,
                out float staticHold01)
            {
                if (abs(speed) < 1e-5 || (scrollDur <= 0.01 && holdDur > 0.01))
                {
                    staticHold01 = 1.0;
                    return 0.0;
                }

                if (holdDur <= 0.01)
                {
                    // Pure continuous slow horizontal flow! Incoming & outgoing ads move in lockstep!
                    staticHold01 = 0.0;
                    return globalTime * speed;
                }

                // Scroll for scrollDur seconds, smoothly brake over brakeDur, then hold stationary!
                float brakeDur = min(0.85, scrollDur * 0.40);
                float tBrakeStart = max(0.0, scrollDur - brakeDur);

                if (ageSeconds <= tBrakeStart)
                {
                    staticHold01 = 0.0;
                    return ageSeconds * speed;
                }
                else if (ageSeconds < scrollDur && brakeDur > 1e-4)
                {
                    float s = (ageSeconds - tBrakeStart) / brakeDur; // [0..1]
                    // f(0)=0, f'(0)=1, f'(1)=0 -> C1 velocity-matched smooth stop!
                    float decelDist = (s - 0.5 * s * s) * brakeDur;
                    staticHold01 = SmoothEase01(s);
                    return (tBrakeStart + decelDist) * speed;
                }
                else
                {
                    staticHold01 = 1.0;
                    return (tBrakeStart + 0.5 * brakeDur) * speed;
                }
            }

            // =====================================================================
            // Authentic Stadium Auto-Sequence Table (Mode 0 = AutoDirectorCycle):
            // Cycles all 6 distinct transitions with ZERO back-to-back duplicates:
            //   0->1: Mode 1 Vertical Trivision Blinds (竖向三面翻百叶窗)
            //   1->2: Mode 3 Vertical Drum-Roll Scroll (上下滚筒推入滚动切换)
            //   2->3: Mode 2 Horizontal Venetian Blinds (横向12层百叶窗翻转)
            //   3->4: Mode 5 Interleaved Shutter Slide (交错滑条百叶对开)
            //   4->5: Mode 6 Stadium Energy Wave (环场像素流光波浪)
            //   5->0: Mode 4 Horizontal Push Scroll (横向推拉滚动切换)
            // =====================================================================
            int PickAutoSequenceTransition(float curIdx)
            {
                int slot6 = (int)fmod(abs(floor(curIdx)), 6.0);
                if (slot6 == 0) return 1; // 竖向三面翻百叶窗
                if (slot6 == 1) return 3; // 上下滚筒滚动切换
                if (slot6 == 2) return 2; // 横向百叶窗逐层翻转
                if (slot6 == 3) return 5; // 交错百叶滑条对开
                if (slot6 == 4) return 6; // 环场像素流光波浪
                return 4;                 // 横向推拉滚动切换
            }

            half4 SampleAtlasRowSafe(float2 ribbonUV, float rowIndex, float rowCount, float2 ddxRibbon, float2 ddyRibbon)
            {
                float invRows = 1.0 / max(rowCount, 1.0);
                float wrappedRow = floor(fmod(max(rowIndex, 0.0), rowCount));
                float topDownRow = clamp(rowCount - 1.0 - wrappedRow, 0.0, rowCount - 1.0);
                float rowMinV = topDownRow * invRows;

                float mipSpanV = clamp(length(ddyRibbon) * invRows * 2.5 + 0.0045, 0.0045, invRows * 0.22);
                float localV = saturate(ribbonUV.y);
                float safeV = lerp(rowMinV + mipSpanV, rowMinV + invRows - mipSpanV, localV);

                float2 atlasUV = float2(ribbonUV.x, safeV);
                float2 ddxAtlas = float2(ddxRibbon.x, ddxRibbon.y * invRows);
                float2 ddyAtlas = float2(ddyRibbon.x, ddyRibbon.y * invRows);
                return SAMPLE_TEXTURE2D_GRAD(_SponsorAtlas, sampler_SponsorAtlas, atlasUV, ddxAtlas, ddyAtlas);
            }

            half3 ApplySponsorAlphaFX(half4 texSample, float2 uvSample, float timeSec, float staticHold01, float fxGain)
            {
                half3 col = texSample.rgb;
                if (fxGain <= 0.001) return col;

                float a = texSample.a;
                float alphaGrad = abs(ddx(a)) + abs(ddy(a));
                float interiorGate = 1.0 - smoothstep(0.018, 0.075, alphaGrad);
                if (interiorGate <= 0.005 || a > 0.94) return col;

                float holdBoost = lerp(0.55, 1.15, staticHold01) * fxGain * interiorGate;

                // 1. Headline Typography (Alpha = 224/255 = 0.878): Gentle Specular Sheen Sweep
                float isHeadline = 1.0 - smoothstep(0.025, 0.048, abs(a - 0.8784));
                if (isHeadline > 0.01)
                {
                    float sweepCoord = frac(uvSample.x * 2.0 - timeSec * 0.36 + uvSample.y * 0.22);
                    float sweepBar = exp(-pow((sweepCoord - 0.5) * 8.5, 2.0));
                    col = col * (1.0 + sweepBar * 0.36 * holdBoost * isHeadline)
                        + half3(0.35, 0.55, 0.75) * (sweepBar * 0.12 * holdBoost * isHeadline);
                }

                // 2. Brand Emblem & Top/Bottom Accent Strips (Alpha = 196/255 = 0.769): Breathing Glow
                float isEmblem = 1.0 - smoothstep(0.025, 0.048, abs(a - 0.7686));
                if (isEmblem > 0.01)
                {
                    float pulse = 0.5 + 0.5 * sin(timeSec * 2.8 + uvSample.x * 6.2831853);
                    col *= (1.0 + (0.06 + 0.20 * pulse) * holdBoost * isEmblem);
                }

                // 3. Chasing Chevrons >>> Phase 1/2/3 (Alpha = 168/140/112)
                float chev1 = 1.0 - smoothstep(0.025, 0.050, abs(a - 0.6588));
                float chev2 = 1.0 - smoothstep(0.025, 0.050, abs(a - 0.5490));
                float chev3 = 1.0 - smoothstep(0.025, 0.050, abs(a - 0.4392));
                float chevAny = saturate(chev1 + chev2 + chev3);
                if (chevAny > 0.01)
                {
                    float phaseIdx = chev1 * 0.0 + chev2 * 1.0 + chev3 * 2.0;
                    float chaseWave = pow(0.5 + 0.5 * sin(timeSec * 5.2 - phaseIdx * 1.65), 2.2);
                    float dimBase = lerp(1.0, 0.68, saturate(holdBoost * 0.70));
                    col = col * lerp(1.0, dimBase + chaseWave * 0.95 * holdBoost, chevAny)
                        + col * (chaseWave * 0.18 * holdBoost * chevAny);
                }

                return col;
            }

            half3 EvalSponsorBannerAtUV(
                float2 rawUV,
                float rowIdx,
                float rows,
                float globalTime,
                float ageSeconds,
                float scrollDur,
                float holdDur,
                float diodeQuantizeBlend,
                float2 virtualRes,
                float2 ddxBase,
                float2 ddyBase)
            {
                float hold01 = 0.0;
                float uScroll = EvalBannerScrollOffset(globalTime, ageSeconds, scrollDur, holdDur, _ScrollSpeed, hold01);
                float2 movedUV = float2(rawUV.x + uScroll, rawUV.y);
                float2 quantUV = (floor(movedUV * virtualRes) + 0.5) / virtualRes;
                float2 finalUV = lerp(movedUV, quantUV, diodeQuantizeBlend);

                half4 s = SampleAtlasRowSafe(finalUV, rowIdx, rows, ddxBase, ddyBase);
                return ApplySponsorAlphaFX(s, movedUV, globalTime, hold01, _IntraFXIntensity);
            }

            half4 LEDFrag(Varyings input) : SV_Target
            {
                float t = GetLEDTime();
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);

                float2 baseUV = input.uvPack.xy;
                float cabinetLocalU = frac(input.uvPack.z);
                float perim01 = frac(input.uvPack.w);

                float panelAspect = 10.5;
                float2 virtualRes = float2(_PixelsPerHeight * panelAspect, _PixelsPerHeight);

                float2 ddxBase = ddx(baseUV);
                float2 ddyBase = ddy(baseUV);

                float2 pixelCoord = baseUV * virtualRes;
                float2 cellFrac = frac(pixelCoord);

                float screenPixelsPerLED = 1.0 / max(max(length(ddx(pixelCoord)), length(ddy(pixelCoord))), 1e-4);
                float nyquistGate = smoothstep(1.65, 3.80, screenPixelsPerLED);
                float distGate = 1.0 - smoothstep(4.2, 12.5, camDist);
                float diodeFade = nyquistGate * distGate * _DiodeSharpness;
                float quantizeBlend = diodeFade * 0.86;

                // =========================================================================
                // 1. Additive Timing Model:
                //    Total Slot = ScrollDuration + StaticHoldDuration + TransitionDuration
                //    Transition NEVER steals seconds from ScrollDuration!
                // =========================================================================
                half3 bannerLinear = half3(0.05, 0.2, 0.6);
                float transitionFlash = 0.0;
                float mechanicalShade = 1.0;

                float scrollDur = max(0.0, _ScrollDuration);
                float holdDur = max(0.0, _StaticHoldDuration);
                float onScreenDur = max(0.5, scrollDur + holdDur);
                float transDur = max(0.30, _TransitionDuration);
                float cycleDur = onScreenDur + transDur;

                if (_UseCustomBanner > 0.5)
                {
                    float holdDummy = 0.0;
                    float localAge = fmod(t, cycleDur);
                    float uScroll = EvalBannerScrollOffset(t, localAge, scrollDur, holdDur, _ScrollSpeed, holdDummy);
                    float2 movedUV = float2(baseUV.x + uScroll, baseUV.y);
                    float2 quantUV = (floor(movedUV * virtualRes) + 0.5) / virtualRes;
                    float2 sampleUV = lerp(movedUV, quantUV, quantizeBlend);
                    bannerLinear = SAMPLE_TEXTURE2D_GRAD(_CustomBannerMap, sampler_CustomBannerMap, sampleUV, ddxBase, ddyBase).rgb;
                }
                else
                {
                    float rows = max(1.0, round(_AtlasRowCount));

                    if (_TransitionStyle == 7)
                    {
                        float lockedAge = fmod(t, onScreenDur);
                        bannerLinear = EvalSponsorBannerAtUV(
                            baseUV, (float)_LockedBannerIndex, rows,
                            t, lockedAge, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                    }
                    else
                    {
                        float totalIndex = t / cycleDur;
                        float curIdx = floor(totalIndex);
                        float nextIdx = curIdx + 1.0;

                        // ageA in [0 .. onScreenDur] = pure undisturbed display; [onScreenDur .. cycleDur] = transition!
                        float ageA = t - curIdx * cycleDur;
                        float ageB = t - nextIdx * cycleDur;
                        float transT = saturate((ageA - onScreenDur) / transDur);

                        if (transT <= 0.001)
                        {
                            bannerLinear = EvalSponsorBannerAtUV(
                                baseUV, curIdx, rows, t, ageA, scrollDur, holdDur,
                                quantizeBlend, virtualRes, ddxBase, ddyBase);
                        }
                        else
                        {
                            int activeMode = _TransitionStyle;
                            if (activeMode <= 0 || activeMode > 6)
                            {
                                activeMode = PickAutoSequenceTransition(curIdx);
                            }

                            if (activeMode == 1)
                            {
                                // -----------------------------------------------------------------
                                // Mode 1: Vertical Trivision Prism Blinds (竖向三面翻百叶窗)
                                // 28 vertical prism columns rotating unhurriedly with 3D squeeze!
                                // -----------------------------------------------------------------
                                const float prismCount = 28.0;
                                float prismCoord = baseUV.x * prismCount;
                                float prismIdx = floor(prismCoord);
                                float prismLocalU = frac(prismCoord);

                                float waveDelay = frac(perim01 * 2.0 + prismIdx * 0.020) * 0.36;
                                float localFlip = SmoothEase01((transT - waveDelay) / 0.64);
                                float showNext = step(0.5, localFlip);

                                float cosFace = abs(cos(localFlip * 3.14159265));
                                float safeCos = max(cosFace, 0.14);
                                float stretchedLocalU = (prismLocalU - 0.5) / safeCos + 0.5;
                                float inPrismFace = smoothstep(-0.04, 0.04, stretchedLocalU)
                                                  * (1.0 - smoothstep(0.96, 1.04, stretchedLocalU));

                                float2 prismUV = float2((prismIdx + saturate(stretchedLocalU)) / prismCount, baseUV.y);
                                half3 colPrism = (showNext < 0.5)
                                    ? EvalSponsorBannerAtUV(prismUV, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase)
                                    : EvalSponsorBannerAtUV(prismUV, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);

                                float tiltSin = sin(localFlip * 3.14159265);
                                mechanicalShade = lerp(1.0, inPrismFace * lerp(0.32, 1.08, cosFace), tiltSin);
                                transitionFlash = tiltSin * inPrismFace * exp(-pow((stretchedLocalU - 0.18) * 5.0, 2.0)) * 0.30;
                                bannerLinear = colPrism;
                            }
                            else if (activeMode == 2)
                            {
                                // -----------------------------------------------------------------
                                // Mode 2: Horizontal Venetian Louver Blinds (横向百叶窗逐层翻转)
                                // -----------------------------------------------------------------
                                const float slatCount = 12.0;
                                float slatCoord = baseUV.y * slatCount;
                                float slatIdx = floor(slatCoord);
                                float slatLocalV = frac(slatCoord);

                                float topDownOrder = (slatCount - 1.0 - slatIdx) / (slatCount - 1.0);
                                float slatDelay = topDownOrder * 0.32 + frac(perim01 * 3.0) * 0.12;
                                float localFlip = SmoothEase01((transT - slatDelay) / 0.56);
                                float showNext = step(0.5, localFlip);

                                float cosFace = abs(cos(localFlip * 3.14159265));
                                float safeCos = max(cosFace, 0.14);
                                float stretchedV = (slatLocalV - 0.5) / safeCos + 0.5;
                                float inBlade = smoothstep(-0.05, 0.05, stretchedV)
                                              * (1.0 - smoothstep(0.95, 1.05, stretchedV));

                                float2 bladeUV = float2(baseUV.x, clamp((slatIdx + saturate(stretchedV)) / slatCount, 0.0, 1.0));
                                half3 colBlade = (showNext < 0.5)
                                    ? EvalSponsorBannerAtUV(bladeUV, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase)
                                    : EvalSponsorBannerAtUV(bladeUV, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);

                                float tiltSin = sin(localFlip * 3.14159265);
                                mechanicalShade = lerp(1.0, inBlade * lerp(0.28, 1.06, cosFace), tiltSin);
                                transitionFlash = tiltSin * inBlade * smoothstep(0.55, 0.95, stretchedV) * 0.26;
                                bannerLinear = colBlade;
                            }
                            else if (activeMode == 3)
                            {
                                // -----------------------------------------------------------------
                                // Mode 3: Vertical Drum-Roll Push Scroll (上下滚筒推入滚动切换)
                                // -----------------------------------------------------------------
                                float perimDelay = frac(perim01 * 2.0) * 0.20;
                                float rollT = SmoothEase01((transT - perimDelay) / 0.80);

                                if (baseUV.y >= rollT)
                                {
                                    float2 uvUp = float2(baseUV.x, saturate(baseUV.y - rollT));
                                    bannerLinear = EvalSponsorBannerAtUV(uvUp, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }
                                else
                                {
                                    float2 uvIn = float2(baseUV.x, saturate(baseUV.y + (1.0 - rollT)));
                                    bannerLinear = EvalSponsorBannerAtUV(uvIn, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }

                                float drumCurve = lerp(1.0, sin(saturate(baseUV.y) * 3.14159265) * 0.35 + 0.68, sin(rollT * 3.14159265));
                                float seamDist = abs(baseUV.y - rollT);
                                mechanicalShade = drumCurve * smoothstep(0.0, 0.018, seamDist + 0.004);
                                transitionFlash = exp(-seamDist * 55.0) * sin(rollT * 3.14159265) * 0.55;
                            }
                            else if (activeMode == 4)
                            {
                                // -----------------------------------------------------------------
                                // Mode 4: Horizontal Carousel Push Scroll (横向推拉滚动切换)
                                // -----------------------------------------------------------------
                                float pushT = SmoothEase01(transT);
                                float tileIdx = floor(baseUV.x);
                                float tileU = frac(baseUV.x);

                                if (tileU >= pushT)
                                {
                                    float2 uvOut = float2(tileIdx + (tileU - pushT), baseUV.y);
                                    bannerLinear = EvalSponsorBannerAtUV(uvOut, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }
                                else
                                {
                                    float2 uvIn = float2(tileIdx + (tileU + 1.0 - pushT), baseUV.y);
                                    bannerLinear = EvalSponsorBannerAtUV(uvIn, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }

                                float seamDist = abs(tileU - pushT);
                                mechanicalShade = smoothstep(0.0, 0.012, seamDist + 0.003);
                                transitionFlash = exp(-seamDist * 65.0) * sin(pushT * 3.14159265) * 0.65;
                            }
                            else if (activeMode == 5)
                            {
                                // -----------------------------------------------------------------
                                // Mode 5: Interleaved Comb Shutter Slide (交错滑条百叶对开切换)
                                // -----------------------------------------------------------------
                                const float bandCount = 8.0;
                                float bandIdx = floor(baseUV.y * bandCount);
                                float isOdd = fmod(bandIdx, 2.0);
                                float centerDist = abs((bandIdx + 0.5) / bandCount - 0.5) * 2.0;
                                float slideT = SmoothEase01((transT - centerDist * 0.22) / 0.78);

                                float tileIdx = floor(baseUV.x);
                                float tileU = frac(baseUV.x);
                                float dirSign = (isOdd > 0.5) ? -1.0 : 1.0;

                                float revealMask = (dirSign > 0.0) ? step(tileU, slideT) : step(1.0 - slideT, tileU);
                                float edgeDist = (dirSign > 0.0) ? abs(tileU - slideT) : abs(tileU - (1.0 - slideT));

                                if (revealMask < 0.5)
                                {
                                    bannerLinear = EvalSponsorBannerAtUV(baseUV, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }
                                else
                                {
                                    float shiftU = (dirSign > 0.0) ? (tileU + 1.0 - slideT) : (tileU - (1.0 - slideT));
                                    float2 uvSlide = float2(tileIdx + shiftU, baseUV.y);
                                    bannerLinear = EvalSponsorBannerAtUV(uvSlide, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                }

                                transitionFlash = exp(-edgeDist * 58.0) * sin(slideT * 3.14159265) * 0.55;
                            }
                            else
                            {
                                // -----------------------------------------------------------------
                                // Mode 6: Stadium Energy Wave + Digital LED Tile Cascade
                                // -----------------------------------------------------------------
                                float2 tileID = floor(float2(baseUV.x * 32.0, baseUV.y * 8.0));
                                float tileJitter = (LEDHash12(tileID + curIdx * 5.17) - 0.5) * 0.14;
                                float waveCoord = frac(perim01 * 2.0 + baseUV.y * 0.09);
                                float edgePos = transT * 1.28 - 0.14;
                                float signedEdge = (1.0 - waveCoord + tileJitter) - edgePos;

                                half3 colA = EvalSponsorBannerAtUV(baseUV, curIdx, rows, t, ageA, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);
                                half3 colB = EvalSponsorBannerAtUV(baseUV, nextIdx, rows, t, ageB, scrollDur, holdDur, quantizeBlend, virtualRes, ddxBase, ddyBase);

                                float showNext = 1.0 - smoothstep(-0.025, 0.025, signedEdge);
                                transitionFlash = exp(-abs(signedEdge) * 28.0) * sin(transT * 3.14159265) * 0.75;
                                bannerLinear = lerp(colA, colB, showNext);
                            }
                        }
                    }
                }

                // =========================================================================
                // 2. Contrast, LED Module Calibration Micro-Variance & Broadcast Sweep
                // =========================================================================
                bannerLinear = pow(max(bannerLinear, half3(1e-4, 1e-4, 1e-4)), _DisplayContrast);

                if (_ModuleVariance > 0.0005)
                {
                    float2 modCell = floor(float2(baseUV.x * 20.0, baseUV.y * 2.0));
                    float hLum = LEDHash12(modCell) - 0.5;
                    float hTemp = LEDHash12(modCell + 19.37) - 0.5;
                    half3 modTint = half3(1.0 + hTemp * _ModuleVariance * 0.7, 1.0, 1.0 - hTemp * _ModuleVariance * 0.7);
                    bannerLinear *= modTint * (1.0 + hLum * _ModuleVariance * 1.8);
                }

                if (_SheenSweepIntensity > 0.001)
                {
                    float sweepWave = frac(perim01 * 2.0 - t * _SheenSweepSpeed * 0.25 + baseUV.y * 0.12);
                    float sweepHighlight = exp(-pow((sweepWave - 0.5) * 9.5, 2.0)) * _SheenSweepIntensity;
                    bannerLinear *= (1.0 + sweepHighlight);
                }

                bannerLinear += half3(0.48, 0.84, 1.0) * transitionFlash;
                bannerLinear *= mechanicalShade;

                // =========================================================================
                // 3. Close-Up SMD RGB Sub-Pixel Diodes & Horizontal Sun-Shade Louvers
                // =========================================================================
                half3 diodeEmission = bannerLinear;
                if (diodeFade > 0.002)
                {
                    float rBar = exp(-pow((cellFrac.x - 0.23) * 7.2, 2.0));
                    float gBar = exp(-pow((cellFrac.x - 0.50) * 7.2, 2.0));
                    float bBar = exp(-pow((cellFrac.x - 0.77) * 7.2, 2.0));

                    float vWindow = smoothstep(0.08, 0.26, cellFrac.y) * (1.0 - smoothstep(0.74, 0.92, cellFrac.y));

                    half3 smdRGB = bannerLinear * half3(rBar, gBar, bBar) * (vWindow * 5.95);
                    float cellLuma = dot(bannerLinear, half3(0.2126, 0.7152, 0.0722));
                    float pkgMask = smoothstep(0.06, 0.18, cellFrac.x) * (1.0 - smoothstep(0.82, 0.94, cellFrac.x)) * vWindow;
                    smdRGB += bannerLinear * (pkgMask * cellLuma * 0.35);

                    diodeEmission = lerp(bannerLinear, smdRGB, diodeFade);
                }

                float seamMask = 1.0;
                if (_CabinetSeamWidth > 0.0005)
                {
                    seamMask = smoothstep(0.0, _CabinetSeamWidth, cabinetLocalU)
                             * smoothstep(0.0, _CabinetSeamWidth, 1.0 - cabinetLocalU);
                }
                float topBotEdge = smoothstep(0.0, 0.015, baseUV.y) * smoothstep(0.0, 0.022, 1.0 - baseUV.y);
                float visorUnderShade = lerp(0.90, 1.0, smoothstep(1.0, 0.86, baseUV.y));
                float bezelMask = lerp(1.0, seamMask * topBotEdge, 0.85) * visorUnderShade;

                float shutter = 1.0 + sin(baseUV.y * 42.0 - t * 9.5) * (_ShutterScanline * (1.0 - diodeFade * 0.5));

                float ndv = max(saturate(dot(N, V)), 1e-4);
                float viewDirectivity = lerp(1.0, pow(ndv, _ViewAngleFalloff), 0.85);

                half3 activeLEDLight = diodeEmission * (_EmissionNits * bezelMask * shutter * viewDirectivity);

                // =========================================================================
                // 4. Physical Matte-Black Louver Face Reflection + Turf Bounce + URP Shadow
                // =========================================================================
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));

                float3 housingN = N;
                if (diodeFade > 0.01)
                {
                    float louverSlope = cos(cellFrac.y * 6.2831853) * 0.22 * diodeFade * _LouverDarkness;
                    housingN = normalize(N + float3(0.0, louverSlope, 0.0));
                }

                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float ndl = saturate(dot(housingN, L));
                float ndh = max(saturate(dot(housingN, H)), 1e-4);

                float visorHousingAO = smoothstep(1.0, 0.84, baseUV.y) * 0.45 + 0.55;
                float smoothVal = 1.0 - _HousingRoughness;
                float specPower = exp2(lerp(3.0, 8.5, smoothVal));
                float fresnel = 0.04 + 0.22 * pow(max(1.0 - ndv, 1e-4), 4.0);
                float sunSpec = pow(ndh, specPower) * smoothVal * 0.28 * mainLight.shadowAttenuation * visorHousingAO;

                half3 sh = max(SampleSH(housingN), half3(0.18, 0.20, 0.24));
                half3 turfBounce = half3(0.14, 0.26, 0.09) * ((1.0 - baseUV.y) * 0.42);
                half3 ambientEnv = (sh + turfBounce) * visorHousingAO;

                half3 housingLit = _HousingTint.rgb * (ambientEnv + mainLight.color * (ndl * mainLight.shadowAttenuation * visorHousingAO))
                                 + mainLight.color * sunSpec
                                 + ambientEnv * (fresnel * 0.25);

                half3 finalColor = housingLit + activeLEDLight;
                finalColor = max(MixFog(finalColor, input.fogFactor), half3(0.0, 0.0, 0.0));
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            CBUFFER_START(UnityPerMaterial)
                half4 _HousingTint;
                float _AtlasRowCount;
                float _UseCustomBanner;

                float _ScrollSpeed;
                float _ScrollDuration;
                float _StaticHoldDuration;
                float _TransitionDuration;
                int   _TransitionStyle;
                int   _LockedBannerIndex;
                float _IntraFXIntensity;
                float _SheenSweepSpeed;
                float _SheenSweepIntensity;

                float _EmissionNits;
                float _DisplayContrast;
                float _PixelsPerHeight;
                float _DiodeSharpness;
                float _LouverDarkness;
                float _ModuleVariance;
                float _CabinetSeamWidth;
                float _ViewAngleFalloff;
                float _ShutterScanline;
                float _HousingRoughness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
                #else
                float3 lightDir = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HousingTint;
                float _AtlasRowCount;
                float _UseCustomBanner;

                float _ScrollSpeed;
                float _ScrollDuration;
                float _StaticHoldDuration;
                float _TransitionDuration;
                int   _TransitionStyle;
                int   _LockedBannerIndex;
                float _IntraFXIntensity;
                float _SheenSweepSpeed;
                float _SheenSweepIntensity;

                float _EmissionNits;
                float _DisplayContrast;
                float _PixelsPerHeight;
                float _DiodeSharpness;
                float _LouverDarkness;
                float _ModuleVariance;
                float _CabinetSeamWidth;
                float _ViewAngleFalloff;
                float _ShutterScanline;
                float _HousingRoughness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
