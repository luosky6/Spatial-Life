# 第三方依赖与许可

> 规则见 [AGENTS.md](AGENTS.md) 规则 9 与 [coding.md](docs/conventions/coding.md) §5。新增依赖须先获批准，再在下表登记。禁止 GPL / AGPL（包括 Ultralytics YOLO 的代码与权重）。

| 名称 | 版本 | 许可证 | 用途 | 是否随包分发 | 核查日期 |
|---|---|---|---|---|---|
| xunit | 2.9.2 | Apache-2.0 | core 测试 | 否 | 2026-12-17 |
| Microsoft.NET.Test.Sdk | 17.12.0 | MIT | core 测试 | 否 | 2026-12-17 |
| xunit.runner.visualstudio | 2.8.2 | Apache-2.0 | core 测试 | 否 | 2026-12-17 |
| PyYAML | ≥6 | MIT | 配置检查脚本 | 否 | 2026-12-17 |
| jsonschema | ≥4.23 | MIT | 配置检查脚本、信封样例检查脚本 | 否 | 2026-12-17 |
| SQLitePCLRaw.core | 2.1.14 | Apache-2.0 | core 本地存储：SQLite 底层绑定（S01-Q1） | 是 | 2026-12-18 |
| SQLitePCLRaw.provider.e_sqlite3 | 2.1.14 | Apache-2.0 | core 本地存储：绑定到 e_sqlite3 原生库的 provider | 是 | 2026-12-18 |
| SQLitePCLRaw.lib.e_sqlite3 | 2.1.14 | Apache-2.0（所含 SQLite 源码为公有领域） | core 本地存储：e_sqlite3 原生库（dotnet 下各平台；Quest arm64 的放置见 SP10） | 是 | 2026-12-18 |
| Newtonsoft.Json | 13.0.3 | MIT | core 事件信封 JSON 序列化（S01-Q2；Unity 侧用 `com.unity.nuget.newtonsoft-json`） | 是 | 2026-12-18 |
| YamlDotNet | 18.1.2 | MIT | core 配置加载：只用其底层解析器的事件流（`Parser`）自行构建节点树，不用 `YamlStream`、不用反射反序列化（S02-Q2）；18.1.2 修复 GHSA-r5w3-c3gf-w53h，已查无其他已知漏洞；Unity IL2CPP 可用性待 SP10（Q-003） | 是 | 2026-12-22 |
| System.Memory（及其传递的 System.Buffers、System.Numerics.Vectors、System.Runtime.CompilerServices.Unsafe） | 4.5.3（4.4.0 / 4.4.0 / 4.5.2） | MIT | SQLitePCLRaw.core 的传递依赖；netstandard2.1 与 Unity 已自带同名程序集，不单独拷入 Unity | 否 | 2026-12-18 |

## 待引入（需 SP 验证后登记）

Meta XR SDK / MRUK、UniVRM、~~YamlDotNet~~（S02 已登记，见上表）、~~SQLite 绑定（已批准 SQLitePCLRaw，Apache-2.0）~~、~~JSON（已批准 Newtonsoft.Json，MIT）~~（S01 已登记，见上表）、检测模型、VAD 模型、ASR/TTS SDK。

SP00 引入（用户 2026-12-17 已批准；见 [device-tests.md](docs/handover/device-tests.md) DT-001；仅列出，不算登记，版本与许可证条款安装时核对）：

| 名称 | 许可证 |
|---|---|
| Meta XR MR Utility Kit（`com.meta.xr.mrutilitykit`） | Meta 专有 SDK 许可协议（名称待确认） |
| Meta XR Core SDK（MRUK 的依赖） | Meta 专有 SDK 许可协议（名称待确认） |
| Unity OpenXR Plugin（`com.unity.xr.openxr`） | Unity 包许可（待确认） |
| XR Plugin Management（`com.unity.xr.management`） | Unity 包许可（待确认） |
| Universal RP（`com.unity.render-pipelines.universal`） | Unity 包许可（待确认） |
