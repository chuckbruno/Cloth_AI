# AGENTS.md — FC26 Pitch Turf Pro Engineering & Agent Handoff Guide

> **Module**: `Assets/FC26PitchTurfPro/` (Branch: `feat/fc26-pitch-turf`)  
> **Audience**: All AI coding agents (Antigravity, Claude Code, Cursor, Codex, Windsurf) continuing work on the FIFA 11v11 Stadium Pitch & 3D Grass System.  
> **Read this entire document before modifying grass shaders, ring instancing parameters, or running terminal commands.**

---

## 🚨 1. CRITICAL SAFETY & WORKFLOW GUARDRAILS

### 1.1 NEVER Cold-Start `Unity.exe -batchmode` From CLI
- **Hardware Protection (`Intel i7-14700KF`)**: Cold-starting a new `Unity.exe` process from PowerShell/Bash triggers simultaneous `BurstILPostProcessor` (all-core AVX2), URP shader compilation, and 28-worker PhysX initialization, which can trip motherboard transient OCP/voltage protection and hard-reboot the host PC.
- **Sanctioned Compile & Verification Workflow**:
  1. **Offline Roslyn C# Compile Check (`~0.5s`, zero Unity launch)**:
     Compile `Assets/FC26PitchTurfPro/Runtime/**/*.cs` and `Assets/FC26PitchTurfPro/Editor/**/*.cs` directly using Unity's bundled `Data/NetCoreRuntime/dotnet.exe` + `Data/DotNetSdkRoslyn/csc.dll` against `Data/Managed/UnityEngine/*.dll` and `Library/ScriptAssemblies/*.dll` (excluding `UnityEngine.UI.dll` duplicate Editor types).
  2. **Live Unity Editor Verification**:
     - Use menu `Tools/FC26 Pitch Turf Pro/Capture 5-Angle Verification Screenshots` or write a trigger file to `Temp/fc26_capture_trigger.txt` so `FC26AutoScreenshotVerifier` renders 5 multi-angle `1920x1080` URP screenshots inside the already-open Unity Editor into `Logs/FC26_Screenshots/`.
     - Use `Tools/FC26 Pitch Turf Pro/Record 4-Clip Grass Showcase Frames (480p / 1080p)` (`FC26ShowcaseVideoRecorder.cs`) to render deterministic 30fps supersampled frame sequences into `Logs/FC26_VideoFrames/`.

### 1.2 Branch Isolation
- Keep `main` (XPBD R&D benchmark) and `release/asset-store` (`GoalNetPhysicsPro` standalone store package) completely untouched unless explicitly asked to merge.
- All grass system scripts, shaders, textures, materials, meshes, prefabs, and demo scenes live strictly inside `Assets/FC26PitchTurfPro/`.

---

## 🏗️ 2. MODULE ARCHITECTURE & FILE MAP

```text
Assets/FC26PitchTurfPro/
├── AGENTS.md                                      # This handoff specification
├── Runtime/
│   ├── FC26PitchTurfPro.Runtime.asmdef            # Runtime assembly (references URP, Mathematics)
│   ├── Core/
│   │   ├── FC26PitchTypes.cs                      # Quality presets (Low..Ultra), 3-ring radii/spacings, themes, mowing enums
│   │   └── FC26PitchController.cs                 # [ExecuteAlways] master controller, 3-ring DrawMeshInstancedProcedural, ball trampling
│   ├── Procedural/
│   │   └── ProceduralPitchAndTuftMeshBuilder.cs   # Subdivided stadium ground mesh + 14-blade scattered micro-sod patch mesh
│   ├── Gameplay/
│   │   └── FC26StadiumCameraShowcase.cs           # Interactive camera bookmarks [5-8], live preset switcher [F1-F4], mowing [M], FPS HUD
│   ├── Shaders/
│   │   ├── FC26PitchCommon.hlsl                   # Simplex stochastic anti-tiling, macro/earthy eval, swirl flow, FIFA SDF lines, unified BRDF & wind
│   │   ├── FC26PitchSurface.shader                # URP ground surface shader (Geometry queue, stochastic normal/AO/albedo + chalk lines)
│   │   └── FC26GrassBlades.shader                 # URP GPU-instanced 3D blade shader (Geometry+10, stochastic ring handoff + blade-locked soft shadows)
│   └── Textures/
│       ├── T_FC26_TurfAlbedo.png                  # 1024x1024 seamless fine grass canopy albedo
│       ├── T_FC26_TurfNormal.png                  # 1024x1024 seamless tangent-space grass blade normal map
│       ├── T_FC26_TurfMaskAO.png                  # 1024x1024 R=Roughness, G=Canopy AO, B=Height
│       ├── T_FC26_PitchMacroMap.png               # 2048x2048 1:1 full-pitch non-repeating R/G=Dark/Light green, B=Earthy-yellow wear spots
│       └── T_FC26_TurfFlowGrain.png               # 1024x1024 seamless multi-scale grass clump orientation swirl vector map
├── Editor/
│   ├── FC26PitchTurfPro.Editor.asmdef             # Editor-only assembly
│   ├── FC26PitchControllerEditor.cs               # Custom Inspector + URP Shadow Distance health check/auto-fixer (95m, 4 cascades)
│   ├── FC26PitchSetupWizardWindow.cs              # Setup Wizard, 1-click Demo Scene builder, and legacy ground upgrader
│   ├── FC26TextureImportPostprocessor.cs          # Enforces sRGB vs Linear, NormalMap, Mipmaps, and 16x Aniso on turf textures
│   ├── FC26AutoScreenshotVerifier.cs              # 5-angle 1080p MSAA hardware screenshot QA suite
│   └── FC26ShowcaseVideoRecorder.cs               # Deterministic 30fps SSAA 4-clip cinema frame renderer (480p & 1080p)
├── Prefabs/
│   └── P_FC26_FIFA11v11_Pitch.prefab              # Ready-to-drop FIFA 105m x 68m 3D grass pitch prefab
└── Demo/Scenes/
    └── FC26_StadiumPitch_Demo.unity               # Full stadium showcase with North/South FIFA goals, corner flags & match ball
```

---

## 🔬 3. CORE RENDERING & SHADER INVARIANTS (DO NOT REGRESS!)

Every visual artifact encountered during development was solved mathematically in `FC26PitchCommon.hlsl`, `FC26PitchSurface.shader`, and `FC26GrassBlades.shader`. **Never break these 6 invariants:**

### 3.1 World-Quantized 3-Ring Camera Snapping (`Zero Sliding / Zero CPU GC`)
- `FC26PitchController.OnBeginCameraRendering` issues **at most 3 procedural instanced draw calls** (`Ring 0`, `Ring 1`, `Ring 2`) using `Graphics.DrawMeshInstancedProcedural` with zero `GameObject` or `Matrix4x4[]` allocations.
- Each ring snaps its grid origin via `anchorCell = floor(camPosLS.xz / spacing)`. Individual cell hashes `FC26Hash32(cellIndex)` are evaluated in **absolute pitch-local integer coordinates**, so grass tufts remain 100% locked to the ground as the camera moves.
- Each instance renders a **14-blade scattered Micro-Sod Patch** (`ProceduralPitchAndTuftMeshBuilder.BuildGrassTuftMesh`, `uv1.xy` = local scatter offset, `uv1.z` = per-blade hash, `uv1.w` = height multiplier), delivering **`~5,100–6,800 blades/m²`** in Ring 0 (`spacing ≈ 4.5–5.2 cm`).

### 3.2 Full-Height Stochastic Blade Handoff (`Zero Blurry Ring Seam`)
- **Anti-Pattern (BANNED)**: Never fade out Ring 0 or Ring 1 by multiplying `targetH` smoothly from `1 -> 0` across the ring boundary. Shrinking blades down into `1 cm` stubby nubs creates a visibly **blurry / bald ring band** between Ring 0 and Ring 1!
- **Required Invariant**: Across the `2.2m` overlap zone (`Ring 0: 7.0..9.2m` overlapping `Ring 1: 7.0..9.2m`, and `Ring 1: 17.8..21.4m` overlapping `Ring 2`), keep surviving blades at **100% full height** and retire/introduce individual blades stochastically via their deterministic `bladeKeepRand` hash:
  ```hlsl
  float bladeActive = saturate((combinedKeep - bladeKeepRand * 0.80) / 0.20);
  ```

### 3.3 Sub-Pixel Zero-Mean Luminance Conservation (`Zero Dark Ring Edge in Game View`)
- **Root Cause**: Upright mowed blades (`5.8 cm` tall, `mowingPhysicalLean = 0.13`, `naturalBladeCurve = 0.11`) at `distXZ = 14m..21m` do not fully occlude neighboring roots and project to `< 2 pixels` vertically in a `Y = 10..18m` Game View camera. If blade root AO (`< 1.0`) is applied without compensation, Ring 1 averages darker than the ground and produces a peppered dark arc right at `ring1OuterRadius` (`21.4m`).
- **Required Invariant**:
  1. Gate micro blade contrast by **both** 3D distance and camera altitude:
     `camHeightDetailGate = 1.0 - smoothstep(4.2, 10.5, camHeight);`
     `closeDetailFade = (1.0 - smoothstep(5.0, 13.5, dist3D)) * camHeightDetailGate * altitudeFade;`
  2. Beyond `macroLeafFade` (`> 6m`), `neutralGrad = lerp(1.0 - depthAmt * 0.42, 1.0 + depthAmt * 0.42, height01)` and `zeroMeanRib` maintain a **strict `1.000` luminance mean**.
  3. Ground `_GrassMaskMap` AO and `_GrassNormalMap` fade smoothly over `10..24m` and share the exact same SH floor `half3(0.25, 0.30, 0.225)` and `FC26ShadeTurfLightUnified` BRDF as `FC26GrassBlades.shader`, guaranteeing **0.0% color/luminance jump** across all ring boundaries.

### 3.4 Triangle-Simplex Stochastic Bombing + Full-Pitch 1:1 Macro Variation
- `FC26SampleStochasticGrad` skews UVs into equilateral simplex triangles and blends 3 hash-offset samples while passing **original continuous `ddx(uvFine), ddy(uvFine)`** into `SAMPLE_TEXTURE2D_GRAD` to preserve 16x anisotropic mipmap filtering without seam artifacts.
- `T_FC26_PitchMacroMap.png` (`2048x2048`) maps **1:1 across the entire `105m x 68m` stadium** (never tiled): `R/G` modulate rich dark/light green growth zones, and `B` places natural earthy-yellow wear spots (`_EarthySpotColor`) in goal mouths, center circle, and random midfield pockets.

### 3.5 View-Angle-Dependent Grass Swirl Grain & EA Sports FC Colorimetry
- `T_FC26_TurfFlowGrain.png` perturbs `mowerDirLocal` into multi-scale clump swirl vectors `fiberDirWS`. `FC26ApplyViewDependentFiberShift` evaluates `dot(-viewXZ, fiberDirWS)` so rotating/orbiting the camera shifts grass patches dynamically between warm sunlit golden-olive (`* half3(1.14, 1.15, 0.94)`) and deep velvet emerald (`* half3(0.86, 0.88, 0.84)`).
- Default `FC26_EuropeanDaylight` palette is calibrated directly against EA Sports FC broadcast footage (target turf mean `≈ sRGB(101, 139, 35)`). Never add positive constant RGB offsets in Linear space (causes milky grey haze) or pure white dielectric specular (tint fiber specular with chlorophyll/tipTint).
- Guard all `pow(x, y)` calls in HLSL with `max(x, 1e-4)` to prevent `FP16 NaN` black horizon specks.

### 3.6 Temporally Rock-Solid Blade-Locked Soft Shadows (`Zero Shadow Swimming`)
- **Anti-Pattern (BANNED)**: Never use `input.positionCS.xy` Interleaved Gradient Noise (`clip(shadowOp - ign)`) inside `GrassShadowFrag`. Because directional shadow cascades move with the camera, shadow-map texel coordinates swim across world space and cause severe shadow flickering in 30fps/60fps video!
- **Required Invariant**: `GrassShadowVert` selects shadow-casting blades via a **world/blade-locked deterministic hash** (`bladeShadowHash`), smoothly tapers `slenderShadowWidth` across `radialShadowFade` (`0.22..0.78 * _RingOuterRadius`) and `altitudeFade` (`4.2..9.5m`), applies the exact same `FC26EvalBladeWindOffset` & `FC26EvalTrampling` as `GrassVert`, and pushes `posWS -= lightDir * 0.006` so URP 4096 Soft Shadow PCF produces airy, zero-swim leaf micro-shadows.

---

## 🧭 4. EXTENSION PLAYBOOK FOR FUTURE AGENTS

1. **Plugging In Custom Artist Grass Meshes or Textures**:
   - Assign `customGrassBladeMesh` (`.fbx`), `customGrassBladeAlbedoAlpha` (`RGBA`), and optional `customGrassBladeNormal` in `FC26PitchController` Inspector (or `Setup Wizard`). The controller automatically normalizes arbitrary mesh bounds via `_MeshReferenceHeight` & `_MeshMinY` and switches `_IsProceduralPatch = 0`.
2. **Adding Player Cleat Trails / Persistent Sliding-Tackle Divots**:
   - Currently `_FC26_TrampleSpheres[8]` handles up to 8 real-time dynamic spheres (balls/players). For persistent match-long wear/cleat trails, bind a `512x512` `R8`/`RG16` `RenderTexture` stamp accumulator mapped `1:1` over `pitchXZ` and feed its mask into `FC26EvalTrampling` + `earthySpotMask`.
3. **Offline Deterministic Video Capture**:
   - Set global shader floats `_FC26_UseCustomTime = 1.0f` and `_FC26_CustomTimeSeconds = frameIndex / fps` (see `FC26ShowcaseVideoRecorder.cs`) so wind waves and blade shadows advance at exact frame-locked intervals regardless of offline render duration.
