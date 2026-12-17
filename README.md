简体中文 | [English](README.en.md)

# SpatialLife

**开源空间智能体与持续性数字生命运行框架**

让数字角色走进你的真实房间：在 Meta Quest 3 的 MR 彩透中看见、记住你的空间，与你对话、互动；摘下头显后，她仍在 PC 上的数字房间里继续生活。本地优先，不部署自有云服务器，PC 为可选增强。

> **项目状态：M0 技术验证阶段。** 目前仓库里只有规格和工程骨架，还没有可以体验的功能。路线见 [规格 §20.1](docs/PROJECT_SPEC.md)。

## 规划中的能力

- Quest 3 独立运行：MR 中的 VRM 人形角色，中文语音对话，支持打断
- 物体识别与三维定位，持久化的空间记忆（“我的杯子在哪？”）
- 真实 / 虚拟双世界：角色只能布置虚拟物品，跨会话恢复到同一个现实位置
- 持续的生命状态与离线补偿；PC 数字房间（M2）；DSH 插件接入（M4）
- 角色包机制：可以替换模型、人格和声音

## 仓库结构

| 目录 | 内容 |
|---|---|
| [`core/`](core/) | 纯 C# 核心（Quest 与 PC 共用，不依赖 Unity） |
| [`unity/`](unity/) | Unity 工程：表现层与设备层 |
| [`schema/`](schema/) | JSON Schema：跨语言契约 |
| [`config/`](config/) | 分层配置：默认值、配置档、本机覆盖 |
| [`content/`](content/) | 随仓库发布的内容（默认角色包） |
| [`bridge-dsh/`](bridge-dsh/) · [`sidecar/`](sidecar/) · [`tools/`](tools/) | DSH 插件 · PC 可选服务 · 录制回放与分析工具 |
| [`docs/`](docs/README.md) | 规格、架构、规范、验证计划 |

## 开发

需要：git、Python ≥ 3.11 + [uv](https://docs.astral.sh/uv/)、.NET SDK 10、git-lfs；Unity 6 LTS + Meta XR SDK（从 SP00 开始需要）。

```bash
make setup
```

```bash
make verify
```

协作规则见 [AGENTS.md](AGENTS.md) 与 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 许可

代码采用 [Apache-2.0](LICENSE)。角色模型、声音等资产另行授权，见 [THIRD_PARTY.md](THIRD_PARTY.md)。本项目与 DeepSeek 及 Meta 无隶属关系；仓库不包含任何第三方角色形象。
