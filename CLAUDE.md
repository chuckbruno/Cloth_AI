# CLAUDE.md — Project Instructions for Claude Code (`Cloth_AI`)

Please read **[AGENTS.md](./AGENTS.md)** in full before making edits or running commands — `AGENTS.md` is the single source of truth shared across all AI coding agents (Claude Code, Antigravity, Cursor, Codex) for this repository.

## Quick Summary & Mandatory Safety Rules

1. **🚨 NEVER run `Unity.exe` (or `Unity.exe -batchmode`) from the terminal/CLI!**
   - Cold-starting `Unity.exe` from CLI on this machine (`i7-14700KF`) triggers a simultaneous `BurstILPostProcessor` AVX2 + shader compiler + 28-thread PhysX transient power spike that causes **an immediate hard PC reboot**.
   - Instead:
     - Verify C# compilation offline in `~0.4s` via Unity's bundled Roslyn `csc.dll` against `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp`.
     - Trigger hot-reloads, benchmarks, or video captures inside the user's already-open Unity Editor by writing request files to `TestOutputs/` (`refresh_request.txt`, `run_request.json`, `video_request.json`, `v_roll_request.json`) and reading `TestOutputs/harness_heartbeat.json`.
2. **Keep Original Assets Untouched**: Do not modify `Assets/Models/SM_GoalNet.fbx`, `Assets/Models/M_Net.mat`, or `Assets/Models/SoccerBall.prefab`.
3. **Preserve `SimulationMode.FixedUpdate`**: Never commit `m_SimulationMode: 2` (`Script`) in `ProjectSettings/DynamicsManager.asset` (must stay `0` so PlayMode `FixedUpdate` runs).
4. **Preserve `FC26Plush` Decoupling**: Keep `FC26Plush` net softness parameters in `Assets/Scripts/GoalNetSim/GoalNetPreset.cs` untouched; control high-speed anti-tunneling strictly via Galilean swept CCD + ball-only `guardPass` in `XPBDGoalNetSolver.cs`, and control ball rebound distance via `maxOutSpd`.

For the complete module map, solver equations, shader rules, and extension guide, see **[AGENTS.md](./AGENTS.md)** and **[README.md](./README.md)**.
