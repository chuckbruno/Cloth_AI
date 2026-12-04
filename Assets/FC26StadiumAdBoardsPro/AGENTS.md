# AGENTS.md — FC26 Stadium AdBoards Pro Engineering & Agent Handoff Guide

> **Module**: `Assets/FC26StadiumAdBoardsPro/` (Branch: `feat/fc26-stadium-adboards`)  
> **Audience**: All AI coding agents continuing work on the Stadium Perimeter 3D LED Advertising Boards system.

---

## 🚨 1. SAFETY & ISOLATION RULES

1. **NEVER Cold-Start `Unity.exe -batchmode` From CLI**: Always verify C# edits offline via Unity's bundled Roslyn `csc.dll` (`~0.4s`) and render screenshots inside the already-open Unity Editor via `Tools/FC26 Stadium AdBoards Pro/Capture 6-Angle LED Verification Screenshots` or `Temp/fc26_adboard_capture_trigger.txt`.
2. **Zero Hard Coupling**: `FC26StadiumAdBoardsPro.Runtime` has zero compile-time dependency on `FC26PitchTurfPro` or `GoalNetPhysicsPro`. `FC26AdBoardSetupWizardWindow` detects `FC26PitchController` dynamically via reflection so the package works both standalone and seamlessly around the FC26 3D grass pitch.

---

## 🏗️ 2. ARCHITECTURE & SHADER INVARIANTS

1. **Dual-Submesh Seamless 3D Cabinet Geometry (`ProceduralAdBoardMeshBuilder.cs`, `CurrentMeshSchemaVersion = 6`)**:
   - **Submesh 0 (`LED Matrix`)**: Continuous full-run seamless ribbons per side (zero vertical black dividers), recessed `2.2 cm` inside the chassis (`chassisFrontStart = screenRecess + 0.018f` to eliminate Z-fighting) and tilted backward `7.5°` toward broadcast cameras. `uv0.x` tracks continuous physical arc-length (`arc / bannerRepeatLength`) with left-to-right non-mirrored orientation on all 4 sides; `uv1.y` stores `[0..1]` around the `360°` stadium loop. Corner junction columns are recessed behind `basePos + outwardDir * 0.096f` and tilted `7.5°` so `45°` beveled LED corners stay unobstructed.
   - **Submesh 1 (`Cabinet Hardware`)**: Vertex-color material IDs (`R` = 6-facet rounded EPDM player-safety top cushion seated flush on visor, `A` = front-top white safety trim stripe, `G` = anodized aluminium frame, bottom rubber plinth & `3.2 cm` top rain/sun louver visor, `B` = rear galvanized steel A-frame kickstands, ground ballast rails & IP65 power/fiber boxes).
2. **Explicit Additive Timing & 6 Broadcast Wipes (`FC26StadiumLEDDisplay.shader`)**:
   - **Additive User-Controlled Timing (`EvalBannerScrollOffset`)**: Total cycle = `scrollDuration` (default `4.2s`, pure uninterrupted display) + `staticHoldDuration` (default `0.0s` = calm continuous horizontal flow at `0.038` ≈ `0.40 m/s`; when `> 0`, smoothly brakes via `C^1` quadratic curve to hold stationary) + `transitionDuration` (default `1.35s`, never eats into `scrollDuration`).
   - **8-Step Authentic Auto-Sequence (`PickAutoSequenceTransition`)**: `AutoDirectorCycle` follows `[竖向百叶窗, 竖向百叶窗, 上下滚筒, 横向百叶窗, 竖向百叶窗, 上下滚筒, 交错滑条, 环场流光]`.
   - **6-Row RGBA FX Sponsor Atlas (`T_FC26_LEDSponsorAtlas.png`, `alphaIsTransparency = false`)**: Alpha encodes intra-banner micro-animation zones (`A=255` static background, `A=224` headline sweeping light bar, `A=196` breathing emblem/border, `A=168/140/112` 3-phase sequential `>>>` chasing chevrons) gated by `ddx(a)/ddy(a)` to prevent bilinear edge rings.
   - **6 Broadcast Transitions (`AutoDirectorCycle = 0`)**: Automatically cycles through (1) `VerticalTrivisionBlinds` (`28` 3D foreshortened rotating vertical prisms), (2) `HorizontalVenetianBlinds` (`12` 3D flipping louver blades), (3) `VerticalDrumRollScroll` (upward cylindrical drum roll), (4) `HorizontalPushScroll`, (5) `InterleavedShutterSlide` (`8` alternating comb bands), and (6) `StadiumWaveWipe` (digital pixel-tile wave).
   - **Anti-Moiré Energy-Conserving SMD RGB Diode Matrix**: Close up (`< 8m`), each virtual LED pixel (`_PixelsPerHeight = 112`) resolves into discrete `R | G | B` vertical sub-pixel diodes scaled by `5.95x` energy conservation; beyond Nyquist (`screenPixelsPerLED < 1.65`), smoothly converges to antialiased emission. Includes subtle `±2.6%` module calibration variance, visor top AO, and grass bounce reflection.
3. **SRP Batcher Compatibility**: Every pass (`ForwardLit`, `ShadowCaster`, `DepthOnly`) in both shaders declares an identical `CBUFFER_START(UnityPerMaterial)` block, with zero hyphens inside `[Header(...)]` attributes.
