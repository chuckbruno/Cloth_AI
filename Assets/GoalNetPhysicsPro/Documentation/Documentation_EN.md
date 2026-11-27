# GoalNet Physics Pro — User Manual (English)

**Version:** 1.0.0  
**Supported Unity Versions:** Unity 2021.3 LTS, 2022.3 LTS, Unity 6 (6000.0+)  
**Supported Render Pipelines:** Universal Render Pipeline (URP) & Built-in Render Pipeline  
**Dependencies:** `com.unity.burst` (1.8+), `com.unity.mathematics` (1.2+)

---

## 1. Overview

**GoalNet Physics Pro** is a high-performance, zero-allocation soccer goal-net and aerodynamic ball physics package powered by **Extended Position-Based Dynamics (XPBD)**, **SIMD4 graph-colored constraints**, and **Unity Burst** native compilation.

### Key Highlights
- **Sub-Millisecond Performance:** Simulates ~2,000 welded net particles and ~7,900 structural/shear/bend constraints in **0.45 – 0.55 ms** per `FixedUpdate` on modern desktop CPUs.
- **Zero High-Speed Tunneling:** Two-way ball-to-net momentum & spin coupling with Galilean relative-frame **Swept Sphere-Triangle Continuous Collision Detection (CCD)** — stops **150+ km/h** point-blank blasts cleanly.
- **3 Broadcast Feel Presets:** One-click switching between **MatchTight** (EPL crisp rebound), **FC26Plush** (next-gen wide dome billow & soft catch), and **StreetLoose** (heavy sag).
- **100% Procedural Goal & Ball Generators:** Built-in FIFA 11v11 (`7.32 × 2.44 m`), Youth 7v7 (`5.0 × 2.0 m`), Futsal 5v5 (`3.0 × 2.0 m`), and Custom goal dimensions with Stadium Stanchion Guy-Wires or Full Box Frames — zero external `.fbx` dependencies.
- **Aerodynamic Magnus Curve & Dual Trail VFX:** Realistic banana free-kicks ($F_M = C_L (\boldsymbol{\omega} \times \mathbf{v})$), twin spin-vortex ribbons, and persistent 3D flight/rebound path visualization.

---

## 2. Quick Start (Under 60 Seconds)

### Option A — Open the Interactive Demo Scene
1. Go to **`Tools -> GoalNet Physics Pro -> Open Interactive Demo Scene`** (or open `Assets/GoalNetPhysicsPro/Demo/Scenes/GoalNetPhysicsPro_Demo.unity`).
2. Press **Play**.
3. Press **`1`–`5`** for close-range shots, **`6`–`8`** for 24m curved free-kicks, or **Left-Click** anywhere on the goal mouth!

### Option B — Add to Any Existing Scene via Setup Wizard
1. Open **`Tools -> GoalNet Physics Pro -> Setup Wizard...`**.
2. Select your desired **Goal Size** (`FIFA_11v11`, `Youth_7v7`, `Futsal_5v5`), **Net Physics Feel** (`FC26Plush`, `MatchTight`, `StreetLoose`), and **Rear Support Frame**.
3. Click **"Create Goal Setup in Current Scene"** — or drag any ready-made prefab from `Assets/GoalNetPhysicsPro/Prefabs/` directly into your scene!

### Option C — Dual-Goal Full Stadium Setup
`GoalNetSimulation` supports arbitrary world position and rotation!
- Place `P_Goal_FIFA_11v11` at `(0, 0, 52.5)` with rotation `(0, 0, 0)` for the North Goal.
- Place a second `P_Goal_FIFA_11v11` at `(0, 0, -52.5)` with rotation `(0, 180, 0)` for the South Goal.
- Assign your match ball `Rigidbody` to `ballRigidbody` on both goals.

---

## 3. Demo Keyboard & Mouse Controls

| Input | Action |
| :--- | :--- |
| **`1` – `5`** | Close-range test shots (`SlowChip`, `MidDrive`, `PowerBlast 150 km/h`, `Ground-Roller High Climb`, `Post-In Ricochet`) |
| **`6` – `8`** | 24m–25.5m Aerodynamic Magnus Banana Free-Kicks (Beckham Left-Curl, Carlos Trivela, Right-Curl) |
| **Left Mouse Click** | Shoot toward cursor target on goal (`-` / `=` adjusts shot speed between 35–165 km/h) |
| **`K` / `X`** | Toggle 24m Curved Free-Kick Click Mode (`K`) and cycle Curve Style (`X`: Auto / Left / Right / KnuckleDip) |
| **`Tab`** | Cycle Net Feel Preset live (`MatchTight` -> `FC26Plush` -> `StreetLoose`) |
| **`R`** | Reset ball and re-settle net to gravity equilibrium |
| **`T`** | Toggle `0.22x` Broadcast Slow-Motion |
| **`L` / `P`** | Toggle Dynamic Slipstream Trail (`L`) and Persistent Full 3D Flight Path (`P`) |
| **`B` / `M` / `H`** | Toggle Striped Spin Ball (`B`), Cutout vs Solid Net (`M`), and On-Screen HUD (`H`) |
| **`C` / `G` / `F` / `V`** | Camera Bookmarks: `8.5m` Spot (`C`), `29m` Free-Kick (`G`), Front-Oblique (`F`), Side Profile (`V`) |
| **`RMB` + `WASD/QE`** | 6-DOF Fly Camera (`Shift` Fast, `Ctrl` Micro-Zoom) |

---

## 4. Component & Scripting API Reference

### `GoalNetSimulation`
Core XPBD + Burst simulation component.
- `SetPreset(GoalNetStylePreset preset, bool resetToEquilibrium = true)`: Switch net physics preset at runtime.
- `NotifyBallTeleported(Vector3 worldPos, float magnusScale = 1f)`: **Important!** Always call this whenever your gameplay script teleports the soccer ball to a new kick/pass position so swept CCD does not sweep across the teleport line.
- `PreSettleNetToEquilibrium(int steps = 240)`: Instantly settles the net into resting gravity drape.

### Using Your Own Custom 3D Goal Net Mesh
If you prefer to use a custom-modeled `.fbx` goal net instead of `ProceduralGoalNetGenerator`:
1. Remove `ProceduralGoalNetGenerator` from the GameObject and assign your custom mesh to `MeshFilter.sharedMesh`.
2. Paint **black vertex colors (`R < 0.5`)** in Blender/Maya on vertices pinned to the posts, crossbar, and ground frame; leave free net vertices **white (`R = 1.0`)**.
3. Set `fallbackGoalWidth`, `fallbackGoalHeight`, and `fallbackPostRadius` on `GoalNetSimulation` to match your custom goalposts.

---

## 5. Performance & Troubleshooting

- **Recommended `Fixed Timestep`:** `0.01` (100 Hz) or `0.01667` (60 Hz) in `Edit -> Project Settings -> Time`.
- **Why does Burst seem slower on the very first frame in Editor?** Burst compiles the native kernel synchronously on startup warmup; in standalone builds (`IL2CPP` / `Mono` with Burst AOT), native code is pre-compiled with zero startup hitch.
- **Render Pipeline Materials:** All custom shaders (`GoalNetPhysicsPro/GoalNetProcedural`, `SoccerBallStriped`, `SoccerBallTrail`) contain both a **URP `HLSLPROGRAM` SubShader** (SRP Batcher compatible) and a **Built-in RP `CGPROGRAM` Fallback SubShader**, so they work automatically without shader conversion!
