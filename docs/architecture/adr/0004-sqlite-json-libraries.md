# ADR-0004 SQLite 绑定与 JSON 库

> 状态：已接受 · 更新：2026-12-18 · 关联：S01-Q1、S01-Q2、Q-005、ADR-0001 · SPEC §13

## 背景
S01 的事件日志与快照需要 SQLite；信封与 payload 需要 JSON 序列化。core 是 `netstandard2.1` 纯 C# 库，要同时在 dotnet 测试和 Unity IL2CPP（Quest，Android arm64）中运行（ADR-0001）；许可证必须能与 Apache-2.0 一起分发，不得引入 GPL / AGPL。`netstandard2.1` 不自带 `System.Text.Json`。

## 决定
- SQLite：**SQLitePCLRaw**（`core` + `provider.e_sqlite3` + `lib.e_sqlite3`，Apache-2.0；e_sqlite3 原生库为 SQLite 公有领域），版本 2.1.14（2.1.11 带已知高危漏洞 GHSA-2m69-gcr7-jv3q）。只在 `SpatialLife.Infrastructure` 中直接使用其底层 API，外面包一层薄封装，不用 ORM。
- JSON：**Newtonsoft.Json**（MIT），只在 Infrastructure 中使用；Unity 侧使用官方包 `com.unity.nuget.newtonsoft-json`。
- `SpatialLife.Abstractions` 不引用任何包：payload 以原始 JSON 文本表示，“内容相同”的判定用 Abstractions 自带的 `CanonicalJson`（严格 JSON 解析与规范化）完成。
- 用户于 2026-12-17 批准（S01 spec §9）。

## 备选方案
| 方案 | 不选的原因 |
|---|---|
| Microsoft.Data.Sqlite（MIT） | 同一原生库，多一层 ADO.NET；保留为 SQLitePCLRaw 在 Quest 上失败时的退路 |
| sqlite-net（MIT） | 依赖反射映射，IL2CPP 裁剪下需要额外 `link.xml`，风险高 |
| System.Text.Json NuGet（MIT） | 在 Unity 中要连带 `System.Memory` 等多个程序集，易与 Unity 自带的冲突 |
| 自写完整 JSON 库 | 维护成本高；只自写了 payload 规范化所需的严格解析器 |

## 后果
- Quest 上原生库的放置与加载、IL2CPP 裁剪，由 SP10 实测（Q-005）；失败时只替换 Infrastructure 内的封装，接口不变。
- 依赖与传递依赖已登记在 `THIRD_PARTY.md`；升级版本按“新增或升级依赖须批准”处理。
- payload 规范化与新增触发器使写入 1 万条约慢 15～25%（S01 状态卡中有对比数据），可以接受。
