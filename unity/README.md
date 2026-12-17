# unity

Unity 工程，Quest MR 与 PC 数字房间共用。**工程在 SP00 中由 Unity Editor 创建**（Unity 6 LTS + URP + Meta XR SDK / MRUK），本目录目前只有说明。

计划结构：

| 路径 | 内容 |
|---|---|
| `Packages/manifest.json` | 通过 `"com.spatiallife.core": "file:../../core/src"` 引用 core |
| `Assets/SpatialLife/Platform.Quest/` | PCA、MRUK、锚点、音频、Android 原生插件 |
| `Assets/SpatialLife/Platform.Pc/` | 数字房间（M2） |
| `Assets/SpatialLife/Presentation/` | 角色（VRM）、UI、虚拟资产渲染 |
| `Assets/Spikes/<SPNN>/` | M0 实验场景，可丢弃 |

规则：业务逻辑不写在这里（AGENTS.md 规则 4）；同一时间只允许一个 Agent 改动本工程（[agent-collaboration.md](../docs/architecture/agent-collaboration.md) §1）。
