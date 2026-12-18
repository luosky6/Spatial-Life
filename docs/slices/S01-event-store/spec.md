# S01 事件与存储基础 — 规格（spec）

> 状态：已实现 · 更新：2026-12-18 · 关联：FR-13、D-14、ADR-0001、ADR-0004、SP10 · SPEC §11.1、§11.2、§13
> 里程碑：M1 · 依赖切片：无 · 依赖验证项：SP10（仅真机部分：Quest 上 IL2CPP 运行，不在本切片验收）

## 1. 目标

为 core 提供所有模块共用的“事件与存储地基”：时间源、UUIDv7 ID、混合逻辑时钟（HLC）、与 schema 一致的事件信封、只追加的本地事件日志、快照，以及写入中途进程被强杀后能完好恢复的存档（带 schema 版本号）。完成后，后续切片只需依赖 `SpatialLife.Abstractions` 中的接口即可写入和回放事件，并能在 dotnet 测试里用 Mock 或 SQLite 两种实现跑同一套契约测试。

## 2. 非目标

- 事件总线、调度器、定时触发快照：由 S02（运行时与配置）负责；本切片只提供快照的保存与恢复 API。
- 配置加载与校验的运行时代码（S02）；本切片只新增配置项及其 schema。
- 任何领域事件的 payload schema（`spatial.*`、`life.*` 等），由各自的切片定义。
- 租约协商、分叉合并、跨节点同步协议（SPEC §11.2，M2/M3）；本切片只保证信封和快照**带有** `lease_epoch`、`branch_id` 字段。
- 存档备份、导出 / 导入 / 删除（现有配置键 `runtime.storage.backups_kept` 的实现）：建议归 S12，见 S01-Q6。
- 在 Quest（Unity IL2CPP）上运行与强杀验证：归 SP10，S01 只交付可被 SP10 直接使用的产物与测试程序。
- 日志压缩、按状态域分库、加密存储。

## 3. 用户场景

本切片没有直接面向用户的界面，“用户”是其他模块与开发者。

1. Runtime（S02）用存储工厂打开 `runtime.storage.database_file`：
   - 新文件 → 建表，写入存档 schema 版本 1 与本机节点 ID；
   - 旧版本 → 在一个事务中按顺序执行已注册的迁移；
   - 版本高于本程序 / 文件损坏 → 拒绝打开，抛出类型化错误，不改动文件（S01-Q5）。
2. 打开后，HLC 以日志中最大的 HLC 为下限继续计时，保证重启后时间戳不回退。
3. 模块构造事件信封（ID 由 `IIdGenerator` 生成，HLC 由 `IHybridLogicalClock` 生成），批量追加到事件日志；同 ID 重复追加被识别为重复，不写第二次。
4. 模块周期性地把自己的状态存成快照（记录快照覆盖到的日志序号）。
5. 进程在任意时刻被强杀；下次启动时：数据库完好，最后一个已提交的批次之前的事件都在，未提交的批次整体不存在；各模块取最近的快照，再回放其后的事件，得到与全量回放相同的状态。

```mermaid
flowchart LR
  A[打开存档] -->|新文件| B[建表 v1 + 节点 ID]
  A -->|旧版本| C[事务内迁移]
  A -->|版本过高 / 损坏| X[拒绝打开 · 类型化错误 · 文件不动]
  B & C --> D[HLC 以日志最大值为下限]
  D --> E[追加事件批次]
  E --> F[保存快照]
  F --> G[强杀 / 重启]
  G --> A
  A --> H[最近快照 + 回放其后事件]
```

## 4. 契约

| 类型 | 名称 | 位置 | 新增 / 修改 |
|---|---|---|---|
| Abstractions 接口 | `IClock` | `core/src/SpatialLife.Abstractions/Time/` | 新增 |
| Abstractions 值类型 / 接口 | `HlcTimestamp`、`IHybridLogicalClock`、`HlcObserveResult` | `core/src/SpatialLife.Abstractions/Time/` | 新增 |
| Abstractions 值类型 / 接口 | `Uuid7`、`IIdGenerator` | `core/src/SpatialLife.Abstractions/Ids/` | 新增 |
| Abstractions 类型 | `EventEnvelope`、`EventSource`、`StateDomain`、`EnvelopeValidator`、`IEventSerializer` | `core/src/SpatialLife.Abstractions/Events/` | 新增 |
| Abstractions 接口 | `IStorage`、`IStorageFactory`、`IEventLog`、`ISnapshotStore`、`StoredEvent`、`Snapshot`、`AppendResult`、`StorageInfo`、存储错误类型 | `core/src/SpatialLife.Abstractions/Storage/` | 新增 |
| Infrastructure 实现 | `SystemClock`、`Uuid7Generator`、`HybridLogicalClock`、`JsonEventSerializer`、`SqliteStorageFactory`（事件日志、快照、迁移） | `core/src/SpatialLife.Infrastructure/` | 新增 |
| Mock 实现 | `ManualClock`、`DeterministicIdGenerator`、`InMemoryStorage` | `core/src/SpatialLife.Providers.Mock/` | 新增 |
| 事件 | 信封本身：`event-envelope.schema.json`（不修改，C# 类型与之对齐） | `schema/events/` | 不变 |
| 测试样例 | 信封合法 / 非法样例，schema 与 C# 共用 | `schema/events/fixtures/envelope/{valid,invalid}/` | 新增（S01-Q3） |
| 配置项 | `runtime.storage.sqlite_synchronous`、`busy_timeout_ms`、`integrity_check_on_open`、`snapshots_kept`；`runtime.clock.hlc_max_drift_ms` | `config/defaults/runtime.yaml` + `schema/config/runtime.schema.json` | 新增（S01-Q4） |

接口签名草案见 [plan.md](plan.md) §2。

## 5. 数据与状态

- **事件日志**：每行保存完整信封字段（`id`、`type`、`schema_version`、`hlc.wall_ms`、`hlc.counter`、`node`、`source`、`domain`、`lease_epoch`、`branch_id`、`correlation_id`、`payload`）加本地追加序号 `seq`。`seq` 只表示本机追加顺序；跨节点的因果顺序以 HLC 为准，全序为 (`wall_ms`, `counter`, `node`, `id`)。
- **只追加**：API 不提供更新和删除；数据库层用触发器拒绝对事件表的 `UPDATE` / `DELETE`。
- **幂等**：同 `id` 且内容相同 → 视为重复，跳过；同 `id` 但内容不同 → 整批拒绝（ID 冲突错误）。这是 SPEC §11.1“按事件 ID 去重”的基础。
  - **澄清（2026-12-18，协调者决定，源自实现审查，用户同意合并）：** “内容相同”指信封各字段相同，且 payload 的**规范化 JSON 文本**相同。规范化规则见 `CanonicalJson`：去掉字符串外的空白，保留成员顺序，数字 token 原样保留（`1.10` 与 `1.1` 视为不同），字符串统一转义；追加前先规范化，再存储和比较。
- **快照**：按组件名（如 `life`、`spatial`）保存；记录 `at_seq`（覆盖到的最后一个日志序号）、HLC、组件状态的 schema 版本、可选 `lease_epoch` / `branch_id`、不透明的 payload 字节。每个组件只保留最近 `snapshots_kept` 份。
- **两种 schema 版本，互不相干**：
  - 存档 schema 版本（整个数据库的表结构），存于数据库元数据；本切片定为 1。已发布的迁移不修改，出问题就新增版本（AGENTS.md §1.3）。
  - 信封里的 `schema_version`（单个事件类型 payload 的版本），由各事件类型自行管理。
- **节点 ID**：首次创建存档时生成一个 UUIDv7 作为本机 `node`，写入元数据，之后不变（S01-Q7）。
- **来源与状态域**：信封必须带 `source` 和 `domain`；`domain = life` 时必须带 `lease_epoch`（与 schema 的 `if/then` 一致）。本切片不新增来源或状态域取值。
- **状态域与写入权**：本切片只存储，不判断某节点是否有权写某个状态域（SPEC §11.1 的写入权由 Runtime 在 M3 实现）。

## 6. 权限与隐私

- 不涉及图像、音频、上传或网络。
- 事件 payload 可能含用户对话等隐私内容：本切片不把 payload 写进日志输出（可观测性日志只记 `id`、`type`、`domain`、`seq`）。
- 存档文件位于应用私有目录（路径由 S02 决定）；不加密（列为非目标，后续由 S12 评估）。

## 7. 失败与边界场景

| 场景 | 期望行为 |
|---|---|
| 系统时钟回拨（含重启后回拨） | UUIDv7 与 HLC 都保持严格递增，不报错 |
| 同一毫秒内大量生成 | UUIDv7 单调递增（计数位溢出时借用下一毫秒）；HLC 计数器递增 |
| 收到远端 HLC 超前本地物理时钟超过 `hlc_max_drift_ms` | 不推进本地时钟，返回“拒绝”结果，由调用方决定丢弃或隔离该事件 |
| 信封字段不合法（ID 不是 UUIDv7、`type` 不符合命名、`domain = life` 缺 `lease_epoch`、payload 不是 JSON 对象） | 追加前校验，整批拒绝，不写任何一条 |
| 批次中有重复 ID（内容相同） | 跳过重复，其余正常写入，结果中逐条标明 |
| 批次中 ID 冲突（同 ID 不同内容） | 整批拒绝 |
| 追加或快照写到一半进程被强杀 | 重启后数据库完整性检查通过；未提交的批次 / 快照整体不存在；已确认提交的全部保留 |
| 存档版本高于本程序 | 拒绝打开，抛出 `StorageVersionTooNewException`，文件字节不变 |
| 存档文件损坏（头部损坏、完整性检查失败） | 拒绝打开，抛出 `StorageCorruptedException`，文件字节不变（用户可见的处理见 S01-Q5） |
| 迁移中途失败 | 事务回滚，版本号不变，抛出 `StorageMigrationException` |
| 数据库被另一进程占用 | 等待至 `busy_timeout_ms`，超时抛出类型化错误 |

## 8. 验收用例

除特别注明外，验证方式均为 `make core-test` 中的自动测试；存储相关用例用同一套契约测试分别跑 Mock 与 SQLite 实现。Quest 上 IL2CPP 的验证归 SP10，不在本表。

| ID | Given | When | Then | 验证方式（自动测试 / DT） |
|---|---|---|---|---|
| S01-AC-01 | `Uuid7Generator` + `ManualClock` | 生成 ID 并转成字符串 | 匹配信封 schema 中 `id` 的正则；版本位为 7、变体位为 `10`；前 48 位等于时钟毫秒 | 自动测试 |
| S01-AC-02 | 时钟固定在同一毫秒，或在生成过程中回拨 | 连续生成 10 000 个 ID | 按生成顺序严格递增（`Uuid7` 比较与字符串字典序都成立），无重复 | 自动测试 |
| S01-AC-03 | `HybridLogicalClock` + `ManualClock`，时钟固定或回拨 | 连续调用 `Now()` | 结果严格递增；`wall_ms` 不小于物理时钟 | 自动测试 |
| S01-AC-04 | 本地 HLC 处于某值 | `Observe(remote)`：远端分别落后、相等、超前但在 `hlc_max_drift_ms` 内、超前超出该值 | 前三种：之后的 `Now()` 大于本地旧值与远端值；第四种：返回拒绝，本地时钟不变 | 自动测试 |
| S01-AC-05 | 存档中最大 HLC 为 H，系统时钟已回拨到 H 之前 | 重新打开存档，生成 HLC | 第一个 HLC 大于 H | 自动测试 |
| S01-AC-06 | `schema/events/fixtures/envelope/` 下的合法 / 非法样例 | 分别用 JSON Schema 校验器与 C# `IEventSerializer.Deserialize` + `EnvelopeValidator` 判定 | 两者结论逐个一致；C# 对每个合法样例“反序列化 → 序列化”的结果与样例在 JSON 语义上相等 | 自动测试（C#）+ `make verify` 中的 schema 校验（方式见 S01-Q3） |
| S01-AC-07 | 由 C# 构造的信封（覆盖所有 `source`、`domain` 取值，含可选字段有 / 无） | 序列化后用 schema 校验 | 全部通过；`domain = life` 缺 `lease_epoch` 时 C# 端在构造或追加时即拒绝 | 自动测试 + schema 校验 |
| S01-AC-08 | 空存档 | 追加若干批次后从 `seq = 0` 读取 | 按追加顺序返回，`seq` 严格递增，每条信封所有字段与写入时相等 | 自动测试（Mock + SQLite） |
| S01-AC-09 | 日志中已有事件 E | 再次追加 E（内容相同）；追加与 E 同 ID 但内容不同的事件 | 前者结果为“重复”，日志条数不变；后者整批拒绝并抛出 ID 冲突错误 | 自动测试（Mock + SQLite） |
| S01-AC-10 | 批次中有一条信封不合法 | 追加该批次 | 整批拒绝，日志条数不变 | 自动测试（Mock + SQLite） |
| S01-AC-11 | SQLite 存档中已有事件 | 绕过 API 直接执行 `UPDATE` / `DELETE` 事件表 | 语句失败，数据不变 | 自动测试（SQLite） |
| S01-AC-12 | 用一个测试用的计数器组件追加 N 条事件，在第 K 条后保存快照 | 读取最近快照并回放 `seq > at_seq` 的事件 | 结果与从头全量回放一致；保存超过 `snapshots_kept` 份后只保留最近的几份 | 自动测试（Mock + SQLite） |
| S01-AC-13 | 子进程持续批量追加，每提交一批就向父进程报告 | 父进程在随机时刻强杀子进程，重复 20 次（次数是测试参数） | 每次重开：完整性检查通过；日志条数是整批的倍数，且不少于已报告的提交数 | 自动测试（SQLite，进程级） |
| S01-AC-14 | 子进程反复保存较大的快照 | 在写快照期间随机强杀，重复 20 次 | 每次重开：完整性检查通过；最近快照要么是上一份、要么是完整的新一份，恢复结果与全量回放一致 | 自动测试（SQLite，进程级） |
| S01-AC-15 | 新文件 / 版本 1 的存档 / 版本更高的存档 / 注册了测试迁移（1→2）的旧存档 / 测试迁移会抛错 | 打开存档 | 新文件：版本为 1 并生成节点 ID；版本 1：正常打开、节点 ID 不变；版本更高：抛出 `StorageVersionTooNewException`，文件哈希不变；有迁移：版本升为 2；迁移抛错：回滚、版本仍为 1 | 自动测试（SQLite） |
| S01-AC-16 | 头部被写坏或截断的存档文件 | 打开存档 | 抛出 `StorageCorruptedException`，文件哈希不变 | 自动测试（SQLite） |
| S01-AC-17 | 本切片全部代码 | 运行架构测试与配置检查 | `Abstractions` 无包引用、core 不出现 `UnityEngine`、模块引用与 `module-dependencies.json` 一致；新增配置项通过 `make check-config` | `make verify` |

## 9. 待确认问题（已全部决定）

**2026-12-17 决定：** 用户同意全部按下表“推荐”一列执行。其中 Q1、Q2、Q4、Q5 由用户批准，Q3、Q6、Q7、Q8 由协调者决定、用户确认。补充修正：S01-Q4 的 `integrity_check_on_open` 取值 `off` 改为 `disabled`（YAML 1.1 会把 `off` 解析成布尔值，见 ADR-0002）。SQLitePCLRaw 与 Newtonsoft.Json 在 Quest IL2CPP 上的可用性，作为全局问题 Q-005 交给 SP10 验证。

下表保留原始候选，供追溯。

| # | 问题 | 候选 | 推荐 |
|---|---|---|---|
| S01-Q1 | **SQLite 绑定库**（需同时用于 dotnet 测试与 Unity IL2CPP / Android arm64；许可证须能与 Apache-2.0 一起分发；禁止 GPL/AGPL）。新增依赖须经用户批准，现在未添加 | A. **SQLitePCLRaw**（`core` + `provider.e_sqlite3` + `lib.e_sqlite3`，Apache-2.0；原生库 e_sqlite3 为 SQLite 公有领域）直接用其底层 API，在 Infrastructure 中写一层薄封装<br>B. **Microsoft.Data.Sqlite**（MIT），ADO.NET 接口，底层仍是 SQLitePCLRaw<br>C. **sqlite-net**（MIT，ORM；Unity 侧有打包好原生库的 `unity-sqlite-net`，MIT） | **A**：依赖最少、无反射 ORM，IL2CPP 裁剪风险最低；只需要追加、按序读、快照几种固定 SQL，不需要 ORM。B 作为退路（同一原生库，换成 ADO.NET 只影响封装层）。C 依赖反射映射，IL2CPP 下需额外 `link.xml`，不推荐。三者在 Quest 上的原生库加载均须 SP10 实测；Unity 侧如何放入 arm64 原生库在 SP10 确定 |
| S01-Q2 | **JSON 库**（信封与 payload 的序列化在 Infrastructure；`netstandard2.1` 不自带 `System.Text.Json`），同样是新增依赖 | A. **Newtonsoft.Json**（MIT；Unity 官方包 `com.unity.nuget.newtonsoft-json` 已提供 IL2CPP 可用的版本）<br>B. **System.Text.Json** NuGet（MIT；在 Unity 中需连带 `System.Memory`、`System.Text.Encodings.Web` 等多个 DLL，易与 Unity 自带程序集冲突）<br>C. 自写只覆盖信封的最小 JSON 读写器，payload 作为原始 JSON 文本透传 | **A**。Abstractions 中 payload 一律以原始 JSON 文本（`string`）表示，不引用任何 JSON 库，日后更换实现只影响 Infrastructure |
| S01-Q3 | **信封与 schema 的一致性测试方式** | A. 在 `schema/events/fixtures/envelope/` 放合法 / 非法样例；C# 测试按目录判定；另加一个 Python 检查（复用已登记的 `jsonschema`），由 `make verify` 调用。需改 `scripts/` 与 `Makefile`（AGENTS.md §1.2），无新依赖<br>B. C# 测试项目引入 **JsonSchema.Net**（MIT，仅测试用，不随包分发），在 dotnet 测试内直接校验 | **A**：不新增依赖，且 schema 的跨语言校验本来就由 Python 负责（`check_config.py`）。若不想改 `scripts/`，选 B |
| S01-Q4 | **新增配置项与暂定值**（改动 `config/defaults/` 与 `schema/` 须经批准） | `runtime.storage.sqlite_synchronous: full`（`full` / `normal`）<br>`runtime.storage.busy_timeout_ms: 5000`<br>`runtime.storage.integrity_check_on_open: quick`（`disabled` / `quick` / `full`）<br>`runtime.storage.snapshots_kept: 3`<br>`runtime.clock.hlc_max_drift_ms: 60000` | 按左列暂定，全部标“初稿”，SP10 实测后修订（并入 Q-004）。`full` 能在掉电时也不丢已提交事务，代价是写入稍慢；进程强杀场景下 `normal` 也安全 |
| S01-Q5 | **存档损坏或版本过高时的行为**（用户可感知） | A. 拒绝打开、不动文件、抛出类型化错误，由上层提示用户；恢复备份等界面归 S12<br>B. 自动把坏文件改名保留，再新建空存档继续运行 | **A**：不自动丢弃或移动用户数据；B 会让角色“失忆”且用户不知情 |
| S01-Q6 | **存档备份**（已有配置键 `runtime.storage.backups_kept`）归哪个切片 | A. S12（存档控制：导出 / 删除 / 导入 / 重启恢复）<br>B. S01 一并实现（定期备份 + 迁移前备份） | **A**，S01 不做文件级备份（迁移在事务内，失败即回滚）。若用户希望迁移前必须有文件级备份，则改为 B 的一部分 |
| S01-Q7 | **节点 ID 的来源** | A. 首次建档时生成 UUIDv7，存入存档元数据<br>B. 由配置项指定（如 `runtime.node_id`） | **A**，用户无需配置。导入存档到另一台设备时节点 ID 如何处理，归 S12 |
| S01-Q8 | **存储接口同步还是异步**（协调者可定） | A. 同步接口；由调用方（S02 的调度器）放到后台线程<br>B. 基于 `Task` 的异步接口 | **A**：SQLite 本地调用本身是同步的，异步包装只增加 IL2CPP 下的状态机开销；需要时 S02 在调度层统一异步化 |
