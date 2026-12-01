# AGENTS.md — Cross-Agent Handoff & Engineering Specification (`Cloth_AI`)

> **Audience**: All AI coding agents (Antigravity, Claude Code, Cursor, Codex, Windsurf, etc.) continuing development on this repository.  
> **Read this entire document before modifying any physics solver, scene setup, or running any terminal commands.**
>
> **📦 BRANCH NOTE (`feat/fc26-pitch-turf` / `release/asset-store` / `main`)**:
> - **`feat/fc26-pitch-turf` (Stadium Pitch & 3D Grass Branch)**: Adds the complete FIFA 11v11 `105m x 68m` hybrid 3D grass system under `Assets/FC26PitchTurfPro/`. **👉 Read [`Assets/FC26PitchTurfPro/AGENTS.md`](./Assets/FC26PitchTurfPro/AGENTS.md) in full before editing any turf scripts, ring instancing parameters, or grass shaders!**
> - **`release/asset-store`**: Commercial Unity Asset Store & UPM Hybrid package located entirely under `Assets/GoalNetPhysicsPro/` (namespaces `GoalNetPhysicsPro` & `GoalNetPhysicsPro.EditorTools`, assemblies `GoalNetPhysicsPro.Runtime` & `GoalNetPhysicsPro.Editor`). All external `.fbx` models are replaced by 100% procedural C# generators (`ProceduralGoalNetGenerator` with Long-Range Attachment `SupportCable` headline tethers + `ProceduralSoccerBallGenerator`), dual URP/Built-in shaders, 4 ready-made Prefabs, `GoalNetSetupWizardWindow`, and `GoalNetPhysicsPro_Demo.unity`.
> - **`main` Branch**: Original R&D benchmark repository (`Assets/Scripts/GoalNetSim/`, `GoalNetAutoHarness.cs`, `GoalNetVideoRecorder.cs`, and `ClothSim.unity`).

---

## 🚨 1. CRITICAL SAFETY & ENVIRONMENT GUARDRAILS (NON-NEGOTIABLE)

### 1.1 NEVER Launch `Unity.exe` From CLI / Terminal (`-batchmode` BANNED)
- **Hardware Hazard**: On high-core desktop CPUs (specifically verified on the author's **Intel i7-14700KF**), cold-starting a new `Unity.exe` process from PowerShell/Bash simultaneously triggers `BurstILPostProcessor` (all-core AVX2 compilation), URP shader compilation, and 28-worker PhysX initialization. This transient AVX2 power spike trips motherboard OCP/voltage protection and causes **an immediate hard PC power-off / reboot**.
- **Sanctioned Workflow**:
  1. **Offline C# Syntax & Type Check (~0.4s, zero Unity launch)**: Compile directly against Unity's generated `.rsp` files using Unity's bundled Roslyn `csc.dll` outputting to a scratch folder:
     ```powershell
     & "<UnityEditorDir>/Data/NetCoreRuntime/dotnet.exe" "<UnityEditorDir>/Data/DotNetSdkRoslyn/csc.dll" "@Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp" "-out:<scratch>/rt_check.dll" "-refout:<scratch>/rt_ref.dll"
     ```
  2. **Live Unity Editor File-IPC (`GoalNetAutoHarness.cs`)**: The user keeps `ClothSim.unity` open in a single interactive Unity Editor instance. Communicate with that running Editor exclusively by writing request files into `<ProjectRoot>/TestOutputs/` (ignored by Git):
     - `TestOutputs/refresh_request.txt` (write `"refresh"`): Triggers `AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate)` when the Editor is in EditMode.
     - `TestOutputs/run_request.json` (e.g. `{"preset":"Both","saveScene":false}`): Runs the deterministic multi-speed benchmark suite and outputs `TestOutputs/telemetry.json` + 8-frame dual-camera contact strips (`shot_*.png`).
     - `TestOutputs/video_request.json` (e.g. `{"outputDir":"..."}`): Runs `GoalNetVideoRecorder.ExecuteVideoSuite` to render 1080p 50fps MP4 showcase clips via FFmpeg stdin pipe.
     - `TestOutputs/v_roll_request.json`: Renders only the standalone `[V]`-view ground-rolling high-climb test clip (`v_roll_telemetry.json`).
     - Monitor status via `TestOutputs/harness_heartbeat.json` (`"state": "loaded" | "compiled_ok" | "running" | "videos_completed"`, `"isCompiling": false`).

### 1.2 Non-Destructive Original Assets
- **NEVER** modify or overwrite `Assets/Models/SM_GoalNet.fbx`, `Assets/Models/M_Net.mat`, or `Assets/Models/SoccerBall.prefab`.
- Always instantiate runtime mesh copies (`Instantiate(sourceMeshAsset)` -> `_SimRuntime`) and restore `sourceMeshAsset` cleanly on `OnDestroy` / `RestoreEditModeCleanState()`.

### 1.3 `Physics.simulationMode` Invariant (`DynamicsManager.asset`)
- `ProjectSettings/DynamicsManager.asset` **MUST** remain `m_SimulationMode: 0` (`SimulationMode.FixedUpdate`).
- Offline harness/video stepping temporarily switches `Physics.simulationMode = SimulationMode.Script` inside a `try / finally` block and restores `SimulationMode.FixedUpdate` before exiting. If `m_SimulationMode: 2` (`Script`) ever leaks into `DynamicsManager.asset`, PlayMode physics (`FixedUpdate`) will freeze completely and left-click shooting will appear broken! Runtime guards in `GoalNetSimulation.EnsureInitialized()` and `SoccerShotController.LaunchShot()` also auto-heal this state.

---

## 🏗️ 2. SYSTEM ARCHITECTURE & MODULE MAP

All active code resides under `Assets/Scripts/GoalNetSim/` (namespace `GoalNetSim`) and `Assets/Scripts/Editor/` (namespace `GoalNetSim.Editor`). *(Note: Any historical references to an older `GoalNetXPBD` prototype are obsolete; `GoalNetSim` is the production implementation.)*

### 2.1 Core Physics Pipeline (`Fixed Timestep = 0.01s / 100 Hz`)

1. **`GoalNetTopologyBuilder` (`Assets/Scripts/GoalNetSim/XPBDGoalNetSolver.cs`)**
   - Welds split UV render vertices of `SM_GoalNet.fbx` via `0.1 mm` world-space spatial quantization (`math.round(fwp * 10000f)`) -> **2,085 unique simulation particles** + `renderToSimMap[]` write-back table.
   - Identifies pinned boundary anchors (`invMass = 0`) from black vertex color (`r < 0.5`) OR geometric proximity to front goalposts (`|x| ≈ 3.718m`), crossbar (`y ≈ 2.50m`), ground base bar (`y < 0.035m`), and top-rear tension stanchions (`z > 3.12m, y > 2.82m`).
   - Builds **6,112 constraints**: structural quad edges + **both orthogonal diagonals (`ConstraintKind.Shear`)** on shared quad faces for isotropic wide-area wave propagation.
   - Runs **Greedy Graph Coloring** so constraints within each color pass share zero vertices, sorts by primary index for cache locality, and packs every 4 constraints into a 96-byte aligned SoA **`SimdConstraintBatch4`**. Incomplete tail lanes point to an isolated dummy vertex at `index = nVerts` (`predX/Y/Z` allocated as `nVerts + 1` with `w = 0`), eliminating inner-loop branches.

2. **`XPBDGoalNetSolver` Burst Kernel (`Assets/Scripts/GoalNetSim/XPBDGoalNetSolver.cs`)**
   - Compiled via `BurstCompiler.CompileFunctionPointer` (`[BurstCompile(FloatMode = FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]`) with `[NoAlias]` raw pointers -> **0.13–0.19 ms/step** on desktop CPUs.
   - **2-Level Broadphase**: Frame-level swept ball AABB (`triPad = 0.75m`) filters `stepCandidateTriangles`; substep-level swept AABB (`rEff + 0.24m`) filters `candidateTriangles` down to ~10–25 active triangles.
   - **Asymmetric Tension / Compression XPBD**: Uses `stretchCompliance` / `shearCompliance` under tension (`len >= restLen`), and high `compressionCompliance` (`~0.03`) under compression (`len < restLen`) so cords buckle softly instead of acting like rigid sheet metal.
   - **Galilean Swept Sphere-Triangle CCD**: Evaluates `EvaluateSweptBallTriangle(bPos + triDisp, bPosNext, rEff, pA, pB, pC)` where `triDisp = ((pA - posA) + (pB - posB) + (pC - posC)) / 3` accounts for fast-receding net triangles, backed by 4-point (`t = 0.25, 0.50, 0.75, 1.0`) segment-vs-triangle closest-point sampling.
   - **Cosine Dome Billow (`FC26Plush` Signature)**: Applies a smooth `(0.5 * (1 + cos(π d / R)))²` aerodynamic/wave dome impulse within `billowRadius` (`1.55m`), sealed near the ball surface via `smoothstep(0.02f, rEff * 1.15f, d)` so contacting triangles never separate ahead of the ball.
   - **Zero-Stiffness Ball Containment (`guardPass`)**: After coupled XPBD + billow iterations finish (allowing the net to deform at 100% natural softness), runs 2 ball-position-only projection passes (`bPosNext += info.pen * info.n`) that **never modify net vertices**. This guarantees `0` tunneling up to `150+ km/h` despite the `107:1` ball-to-knot mass ratio (`0.45 kg` vs `0.0042 kg`) without stiffening the net.
   - **Velocity Derivation, Spin-Net Grip & Rebound Ceiling**:
     - Two-way tangential friction (`cross(bAngVel, -ballRadius * nAvg)`) spins up oblique shots, makes high-spin banana shots bite sideways inside the pocket, and lets high-topspin ground rollers (`ω_x ≈ 135–150 rad/s`) **climb up the sloped back net (`y = 0.11m -> 1.85m`)** when `vtAfter.y > 0` below roof height (`y <= 2.12m`).
     - Outward normal velocity `vnPost` is explicitly clamped by `maxOutSpd = clamp(impactRef * (0.04 + 0.25 * ballRestitution), 0.7, 4.8)` so the wide unloading `FC26Plush` dome never catapults/slingshots the ball far out of the goal (`~2.26 m/s` on `FC26Plush` vs `~1.90 m/s` on `StreetLoose`).

3. **`GoalNetSimulation` & Aerodynamics (`Assets/Scripts/GoalNetSim/GoalNetSimulation.cs`)**
   - Manages `NativeArray` lifecycles, mesh vertex/normal synchronization, and pre-impact **Magnus Curve Force**:
     $$\mathbf{F}_M = (C_L \cdot s_{\text{shot}}) \, (\boldsymbol{\omega} \times \mathbf{v})$$
   - Unlocks `ballRigidbody.maxAngularVelocity = 150f` (Unity's default `7 rad/s` cap kills curve balls and ground-climbing topspin!).
   - Post-impact grass rolling damping (`exp(-2.5 * dt)`) is gated behind `if (_hasShotContacted && ...)` so intentional pre-impact ground daisy-cutters keep full speed across the turf into the net.

4. **Interactive Controls, Ballistic Solver & VFX**
   - `SoccerShotController.cs`:
     - `[1-5]` close-range benchmark shots; `[6-8]` 24–25.5m Beckham / Roberto Carlos / Left-Wing banana free kicks;
     - `[K]` toggles interactive **24m Free-Kick Left-Click Mode** (`[X]` cycles `AutoBanana`, `LeftCurl`, `RightCurl`, `KnuckleDip`), powered by an **8-iteration discrete forward-Euler ballistic inverse solver (`SolveCurvedShotVelocity`)** that compensates for Magnus lift, gravity, linear drag (`0.18`), and angular drag (`0.22`) in `< 0.02 ms` so the ball bends ~3m around an imaginary wall and lands within `< 2 cm` of the clicked target;
     - Omni-camera ray resolver (`ResolveGoalTargetFromRay`) so left-click shooting works from front `[C]`, 24m `[G]`, close-up `[F]`, side-rear `[V]`, or inside the goal.
   - `RuntimeCameraController.cs`: Unscaled-time (`Time.unscaledDeltaTime`) 6-DOF fly camera (`nearClipPlane = 0.04m`) responsive even during `[T]` `0.22x` slow-motion.
   - `SoccerBallTrailController.cs` + `SoccerBallTrail.shader`:
     - `[L]` 3-slot pooled fading speed-gradient slipstream ribbon + twin spin-phase vortex filaments;
     - `[P]` Persistent full-shot 3D curve split into pre-impact amber-gold flight + red 3D impact sphere + post-impact emerald/cyan rebound + `y = 0.018m` turf shadow projection;
     - Exposes `BeginOfflineShotTrail`, `StepOfflineTrail(simTime, dt)`, and `CleanupOfflineTrailObjects` for deterministic EditMode video recording.
   - `GoalNetVideoRecorder.cs`: Deterministic `1920×1080` `50 FPS` offline renderer (`1.0x`, `0.5x`, and vertex/quaternion-interpolated `0.25x` ultra-slow-motion). Always pre-settles the net for `NetSettleSteps = 320` (`3.20s`) before every shot so the net starts motionless in gravity equilibrium, encodes via pure-ASCII temporary paths through physical `ffmpeg.exe` (`-i pipe:0 -vf vflip` — note `-vf` MUST follow `-i pipe:0`!), and copies to final destination paths.

---

## ⚖️ 3. TUNING INVARIANTS (LESSONS LEARNED — DO NOT REGRESS)

1. **Never Stiffen `FC26Plush` Net Parameters to Fix Tunneling or Rebound**
   - The current `FC26Plush` parameters in `GoalNetPreset.cs` (`substeps = 3, constraintIterations = 2, postCollisionIterations = 1, nodeMassKg = 0.0042f, restLengthScale = 1.046f, stretchCompliance = 4.5e-6f, shearCompliance = 1.8e-5f, bendCompliance = 2.5e-4f, compressionCompliance = 3.0e-2f, airDampingPerSec = 0.95f, billowRadius = 1.55f, billowStrength = 0.52f`) were explicitly validated by the user as the ideal soft FC26 net feel.
   - Earlier experiments raising `substeps` to `4` or `nodeMassKg` to `0.0098f` made the net visually stiff and lifeless. Always keep **net visual softness**, **geometric anti-tunneling (`guardPass`)**, and **ball exit speed (`maxOutSpd`)** strictly decoupled!
2. **SRP Batcher Shader Compatibility (`URP 14`)**
   - In custom URP HLSL shaders (`SoccerBallStriped.shader`, `GoalNetProcedural.shader`), every pass (`ForwardLit`, `ShadowCaster`, etc.) must declare the **exact same `CBUFFER_START(UnityPerMaterial)` layout**, and use `normalize(GetWorldSpaceViewDir(positionWS))` if `ShaderVariablesFunctions.hlsl` lacks `GetWorldSpaceNormalizeViewDir`.
3. **Unity Mono `Process.Start` + FFmpeg on Windows**
   - Prefer resolving the physical `ffmpeg.exe` binary inside `%LOCALAPPDATA%\Microsoft\WinGet\Packages\...` over the `WinGet\Links\ffmpeg.exe` reparse point.
   - Always pass pure-ASCII output file paths on the `ffmpeg` command line under Unity Mono, then `File.Copy` to Unicode/Chinese filenames in C#; drain `StandardError` via `BeginErrorReadLine()` to prevent pipe buffer deadlocks.

---

## 🧭 4. EXTENSION PLAYBOOK FOR FUTURE AGENTS

- **Adding Multi-Ball Simultaneous Net Collisions**:
  - Currently `XPBDNativeContext` takes a single active ball (`ballStartPos`, `ballPhysXEndPos`, `ballVelIn`, `ballAngVelIn`). To support N simultaneous balls in `GoalNetSim`, pass a `NativeArray<BallSimState>` pointer + `ballCount` into `XPBDNativeContext` and loop the broadphase + `EvaluateSweptBallTriangle` + `guardPass` over `0 .. ballCount - 1`.
- **Adding Net Impact Audio / Controller Haptics**:
  - Read `GoalNetSimulation.LastHadContact`, `LastBallPocketDepthM`, and `LastMaxEdgeStrain` in a separate `MonoBehaviour` — trigger a cord-whoosh SFX scaled by `impactSpeed` on the rising edge of `LastHadContact`.
- **Adding Custom Goal Dimensions / New Net Meshes**:
  - `GoalNetTopologyBuilder` transforms vertices via `transform.localToWorldMatrix`. If replacing `SM_GoalNet.fbx` with a differently sized goal, either paint pinned border vertices black (`vertexColor.r < 0.5`) in DCC or update the fallback geometric bounds in `GoalNetTopologyBuilder.BuildFromMesh` and `GoalFrameBuilder.cs`.

---

## 📌 5. GIT MILESTONES

- Tag `v1.0-baseline` (`951de0a`): Initial verified XPBD + Burst SIMD4 solver passing 10-shot multi-speed adversarial audit (`< 0.20 ms`, `0` tunneling).
- Latest `main`: Full `FC26Plush` decoupled soft-dome physics, zero-stiffness Galilean anti-tunneling, ground-roller `1.85m` net climbing, Magnus aerodynamics + 24–25.5m ballistic inverse free-kick mode, striped match ball + dual trajectory VFX, 6-DOF camera, and 1080p 50fps FFmpeg video recorder.
