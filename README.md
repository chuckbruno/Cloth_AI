# Cloth_AI — Unity XPBD + Burst 实时足球与球门网物理仿真系统

基于 **Unity 2022.3 (URP)** 从零手写的高性能实时足球射门与球网物理模拟工程。底层采用 **XPBD（扩展位置动力学）+ 图着色 SIMD4 向量化 + Unity Burst 编译** 实时解算整张球网的形变、波浪扩散与球—网双向旋转耦合，并内置 **马格努斯效应（Magnus Effect）空气动力学**、**25 米大弧线任意球离散弹道反解** 与 **双层三维轨迹特效**。

---

## 一、核心特性与实测指标

| 指标 / 模块 | 实测数据与表现 |
| --- | --- |
| **引擎环境** | Unity `2022.3.62f2` · Universal Render Pipeline (`URP 14.0.12`) · `Fixed Timestep = 0.01s (100 Hz)` |
| **球网物理规模** | **2,085 个**空间焊接物理质点 · **6,112 条**结构边与双对角线各向同性剪切约束 |
| **求解器性能** | Burst + AVX2 四通道 `SimdConstraintBatch4` 并行求解，单步平均耗时仅 **`0.13 ~ 0.19 ms`**（零 GC） |
| **高速防穿网** | 伽利略相对位移连续碰撞检测（Swept CCD）+ 零刚度单向球心夹紧，**`40 ~ 150+ km/h` 全速域 0 穿网、0 NaN** |
| **三套球网预设** | `MatchTight`（英超紧绷脆弹方网）/ `FC26Plush`（FC26 柔顺大鼓包与贴地高爬网）/ `StreetLoose`（街头重垂吸能网） |
| **马格努斯弧线球** | 实时解算 $\mathbf{F}_M = C_L (\boldsymbol{\omega} \times \mathbf{v})$，支持 24~25.5m 贝克汉姆内旋、卡洛斯外脚背、C罗电梯下坠及鼠标“指哪打哪”弹道反解 |
| **轨迹与视觉** | 程序化彩条比赛用球 Shader（清晰呈现 `800+ RPM` 自转）、速度渐变流光双螺旋气旋拖尾、金/翠双色完整三维轨迹与草皮投影 |

---

## 二、快速上手（1 分钟运行）

1. 使用 **Unity 2022.3.x** 打开本仓库根目录。
2. 在 Project 面板双击打开主场景：**`Assets/Scenes/ClothSim.unity`**。
3. 点击顶部 **▶ Play** 按钮即可直接交互试玩（左上角自带实时物理耗时、球速、转速与控制面板 HUD）。

### 运行时键鼠快捷键一览

| 按键 / 操作 | 功能说明 |
| --- | --- |
| **`鼠标左键 (LMB)`** | 朝着鼠标指向的球门位置射门（默认点球点近射；开启 `K` 后变为 **24m 大弧线任意球指哪打哪**） |
| **`1` ~ `5`** | 近距离预设射门：`1` 慢速下旋挑射 (`40 km/h`) / `2` 中距弧线 (`90 km/h`) / `3` 贴脸重炮 (`150 km/h`) / `4` 死角香蕉球 (`125 km/h`) / `5` 击中立柱内侧弹入 (`110 km/h`) |
| **`6` / `7` / `8`** | 远距离大弧线任意球：`6` 24m 贝克汉姆右路内旋死角 / `7` 25.5m 卡洛斯外脚背暴力香蕉球 / `8` 24m 左路右旋死角 |
| **`K`** | 开关 **24m 远距离任意球鼠标点击模式**（自动切换远景全景机位 + 8 轮离散弹道反解） |
| **`X`** | 循环切换任意球弧线脚法：`Auto-Banana`（智能内旋）/ `Left-Curl`（左旋）/ `Right-Curl`（右旋）/ `Topspin-Dip`（电梯急速下坠） |
| **`-` / `=`**（或 `[` / `]`） | 实时增减鼠标左键射门球速（`35 ~ 165 km/h`） |
| **`Tab`** | 实时热切换三套球网物理预设：`MatchTight` → `FC26Plush` → `StreetLoose` |
| **`P`** | 开关 **完整三维运动轨迹**（触网前暖金色弧线 + 红色触网锚点 + 触网后翠绿回弹线 + 草皮垂直阴影线） |
| **`L`** | 开关 **实时速度渐变流光拖尾 + 双螺旋气旋丝带** |
| **`T`** | 开关 **`0.22x` 子弹时间慢动作**（方便近距离观察大鼓包扩散与球体旋转咬网） |
| **`B` / `M`** | `B` 切换彩条比赛球材质与原始材质；`M` 切换程序化镂空球网 Shader 与原始材质 |
| **`R`** | 重置足球位置并将球网恢复至初始静止状态（默认连续射门会保留球网当前的实时晃动惯性） |
| **`C` / `G` / `F` / `V`** | 一键机位书签：`C` 默认门前视角 / `G` 24m 任意球全景 / `F` 网窝微距视角 / `V` 球门侧后方大鼓包观察视角 |
| **`右键按住 + WASD/QE`** | 6 自由度飞行相机（按住 `Shift` 加速、`Ctrl` 微距慢移；中键平移；滚轮缩放） |

---

## 三、工程目录结构

```text
Assets/
├─ Models/                              # 原始美术资产（保持只读零侵入，运行时实例化副本）
│  ├─ SM_GoalNet.fbx                    # 四面连体球门网网格（顶网 + 左右边网 + 后网）
│  ├─ M_Net.mat                         # 原始球网材质
│  └─ SoccerBall.prefab                 # 5 号标准足球预制体（0.45 kg, 半径 0.11 m）
├─ Scenes/
│  └─ ClothSim.unity                    # 主演示与测试场景
└─ Scripts/
   ├─ GoalNetSim/                       # 核心运行时物理与视觉模块
   │  ├─ XPBDGoalNetSolver.cs           # Burst + SIMD4 图着色 XPBD 核心求解器与球—网连续碰撞内核
   │  ├─ GoalNetSimulation.cs           # 球网生命周期、NativeArray 缓冲管理、马格努斯空气动力学耦合
   │  ├─ GoalNetPreset.cs               # 三套球网风格参数预设（MatchTight / FC26Plush / StreetLoose）
   │  ├─ GoalFrameBuilder.cs            # 程序化标准球门柱、横梁胶囊碰撞体与后方张力支架生成
   │  ├─ SoccerShotController.cs        # 交互射门控制、24m 任意球离散弹道反解器与实时 HUD
   │  ├─ SoccerBallTrailController.cs   # 双层轨迹系统（流光气旋拖尾 + 持久金/翠三维运动曲线）
   │  ├─ RuntimeCameraController.cs     # 不受慢动作影响的 6-DOF 自由飞行与多机位书签相机
   │  ├─ GoalNetVisualController.cs     # 程序化编织绳网材质切换控制
   │  ├─ SoccerBallVisualController.cs  # 程序化彩条比赛用球材质切换控制
   │  ├─ Shaders/
   │  │  ├─ GoalNetProcedural.shader    # URP 程序化立体绳结镂空球网 Shader
   │  │  ├─ SoccerBallStriped.shader    # URP SRP-Batcher 兼容彩条旋转观察足球 Shader
   │  │  └─ SoccerBallTrail.shader      # URP 速度流光与气旋丝带透明 Shader
   │  └─ Materials/                     # 自动关联的球网、球门柱、草坪、彩条球与轨迹材质
   └─ Editor/
      ├─ GoalNetAutoHarness.cs          # 编辑器常驻热重载/自动化多球速基准测试与双机位抽帧工具
      └─ GoalNetVideoRecorder.cs        # 1080p 50fps 确定性物理步进 + FFmpeg 管道高清视频录制器
```

---

## 四、关键技术亮点

1. **柔顺大鼓包与高速防穿网彻底解耦**
   - 传统布料模拟一旦为了防穿网而提高子步或加重节点，球网就会瞬间变硬失去波浪感。本工程保持 `FC26Plush` 轻盈柔顺参数（`nodeMass = 4.2g`, `restLengthScale = 1.046`, `billowRadius = 1.55m`）完全不动，通过 **伽利略相对位移扫掠检测（`triDisp`）** 与子步末尾 **2 轮零刚度单向球心位置夹紧** 从几何上杜绝穿网，并单独夹紧法向出网速度天花板（`maxOutSpd`），彻底消除大鼓包“蹦床式弹飞”。
2. **贴地重炮顺网滚爬物理**
   - 解锁足球高转速上限（`150 rad/s`），保留触网前草皮高速滑滚与倾斜后网向上的切向滚动耦合——高速前滚上旋贴地球撞入静止的 `FC26Plush` 后网底部时，会真实咬住网绳推着大鼓包一路向上滚爬至 `1.85m` 高处再温柔回落。
3. **自动化基准测试与高清实机录制**
   - 编辑器顶部菜单提供 **`GoalNetSim -> Run Benchmark Suite Now`**（自动跑完多球速测试并输出 `TestOutputs/telemetry.json` 与 8 帧双机位接触条带图）以及 **`GoalNetSim -> Record Showcase Videos Now`**（若系统已安装 `ffmpeg`，可一键在后台输出全套 `1920×1080 50fps` 实机演示 MP4）。

---

## 五、AI Agent 协作开发说明

本仓库根目录包含专为 AI 编程助手（Antigravity / Claude Code / Cursor / Codex 等）编写的完整架构交接与硬件安全规范文档：

- **[AGENTS.md](./AGENTS.md)**（主规范文档，含核心架构不变量、文件级职责映射、编辑器 IPC 自动化协议与历史踩坑禁令）
- **[CLAUDE.md](./CLAUDE.md)**（Claude Code 自动加载入口，同步对齐 `AGENTS.md` 核心约束）

后续使用任何 AI Agent 继续迭代本工程前，Agent 会自动读取上述文件以无缝接续开发。
