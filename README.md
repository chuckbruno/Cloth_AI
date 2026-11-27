# GoalNet Physics Pro (`release/asset-store` Branch)

This branch contains the **100% self-contained, zero-third-party-asset commercial Unity Asset Store build** of **GoalNet Physics Pro**, packaged cleanly under a single root folder:

```text
Assets/GoalNetPhysicsPro/
├── package.json                          # Hybrid UPM & Asset Store package manifest
├── README.md                             # Package quick-reference
├── Documentation/
│   ├── Documentation_EN.md               # Offline English manual
│   └── Documentation_CN.md               # Offline Chinese manual (中文使用手册)
├── Demo/
│   └── Scenes/
│       └── GoalNetPhysicsPro_Demo.unity  # Self-contained interactive showcase scene
├── Prefabs/
│   ├── P_Goal_FIFA_11v11.prefab          # Regulation 7.32 x 2.44m Stadium Goal (FC26Plush)
│   ├── P_Goal_Youth_7v7.prefab           # 5.0 x 2.0m Youth 7v7 Goal (MatchTight)
│   ├── P_Goal_Futsal_5v5.prefab          # 3.0 x 2.0m Futsal 5v5 Goal (StreetLoose)
│   └── P_SoccerBall_Match.prefab         # Size-5 Match Ball with Striped Spin & Dual Trails
├── Runtime/
│   ├── GoalNetPhysicsPro.Runtime.asmdef  # Isolated Runtime assembly (Burst + Mathematics)
│   ├── Core/                             # XPBD SIMD4 Burst solver, presets & simulation MonoBehaviour
│   ├── Procedural/                       # 100% procedural 4-panel goal net, frame & cube-sphere ball
│   ├── Visuals/                          # Cutout net cord, 3-band spin ball & dual trail controllers
│   ├── Gameplay/                         # 8 preset shots, 24m Magnus ballistic solver & 6-DOF camera
│   ├── Shaders/                          # Dual Render Pipeline shaders (URP + Built-in RP fallback)
│   ├── Materials/                        # Auto-generated materials & PhysicMaterials
│   └── Meshes/                           # Pre-baked procedural meshes for instant Prefab previews
└── Editor/
    ├── GoalNetPhysicsPro.Editor.asmdef   # Isolated Editor assembly
    ├── GoalNetSimulationEditor.cs        # Custom Inspectors with 1-click presets & Burst telemetry
    └── GoalNetSetupWizardWindow.cs       # Setup Wizard & GameObject -> 3D Object creation menus
```

---

## How to Upload to Unity Asset Store

1. Switch to this branch (`git checkout release/asset-store`) and open the project in **Unity 2022.3 LTS**.
2. Open **Window -> Package Manager**, click **`+` -> Add package by name...** (or search Unity Registry) and install **Asset Store Publishing Tools** (`com.unity.asset-store-tools`).
3. Create your draft package in the [Unity Publisher Portal](https://publisher.unity.com/).
4. In Unity Editor, open **Tools -> Asset Store -> Validator**:
   - Set Package Path to `Assets/GoalNetPhysicsPro`
   - Click **Validate** to verify 0 errors.
5. Open **Tools -> Asset Store -> Uploader**:
   - Select **Folder Upload** -> choose `Assets/GoalNetPhysicsPro`
   - Check **Include dependencies** (only `com.unity.burst` and `com.unity.mathematics` from Unity Registry are needed) and click **Upload**!

> **Note:** Looking for the research prototype, WeChat technical article benchmarks, and original `ClothSim` development history? Switch back to the `main` branch (`git checkout main`).
