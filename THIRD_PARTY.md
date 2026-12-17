# 第三方依赖与许可

> 规则见 [AGENTS.md](AGENTS.md) 规则 9 与 [coding.md](docs/conventions/coding.md) §5。新增依赖须先获批准，再在下表登记。禁止 GPL / AGPL（包括 Ultralytics YOLO 的代码与权重）。

| 名称 | 版本 | 许可证 | 用途 | 是否随包分发 | 核查日期 |
|---|---|---|---|---|---|
| xunit | 2.9.2 | Apache-2.0 | core 测试 | 否 | 2026-12-17 |
| Microsoft.NET.Test.Sdk | 17.12.0 | MIT | core 测试 | 否 | 2026-12-17 |
| xunit.runner.visualstudio | 2.8.2 | Apache-2.0 | core 测试 | 否 | 2026-12-17 |
| PyYAML | ≥6 | MIT | 配置检查脚本 | 否 | 2026-12-17 |
| jsonschema | ≥4.23 | MIT | 配置检查脚本 | 否 | 2026-12-17 |

## 待引入（需 SP 验证后登记）

Meta XR SDK / MRUK、UniVRM、YamlDotNet、SQLite 绑定（已批准 SQLitePCLRaw，Apache-2.0）、JSON（已批准 Newtonsoft.Json，MIT）、检测模型、VAD 模型、ASR/TTS SDK。

SP00 引入（用户 2026-12-17 已批准；见 [device-tests.md](docs/handover/device-tests.md) DT-001；仅列出，不算登记，版本与许可证条款安装时核对）：

| 名称 | 许可证 |
|---|---|
| Meta XR MR Utility Kit（`com.meta.xr.mrutilitykit`） | Meta 专有 SDK 许可协议（名称待确认） |
| Meta XR Core SDK（MRUK 的依赖） | Meta 专有 SDK 许可协议（名称待确认） |
| Unity OpenXR Plugin（`com.unity.xr.openxr`） | Unity 包许可（待确认） |
| XR Plugin Management（`com.unity.xr.management`） | Unity 包许可（待确认） |
| Universal RP（`com.unity.render-pipelines.universal`） | Unity 包许可（待确认） |
