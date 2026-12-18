# S01 事件与存储基础 — 任务（tasks）

> 状态：已实现 · 更新：2026-12-18 · 关联：S01 · 规格：`./spec.md` · 方案：`./plan.md`

## 当前状态（每次停下前更新；跨会话交接只看这里）
- 进度：T01～T11 完成；协调者审查的 3 条必须修、8 条建议修和 type 正则顺手项已全部修完（2026-12-18，分支 `claude/s01-impl-006891`，已合入 main d957864 并推送）。AC-01～AC-16 由 `SpatialLife.Infrastructure.Tests` 140 项覆盖全绿（约 23 s），AC-17 由 `make verify` 覆盖；协调者已复验通过（2026-12-18，bb8800c）。
- 已定决定：S01-Q1～Q8 全部按推荐（spec §9）；审查修复 1（payload 规范化）与 8（HLC 下限计入快照）见“计划外改动”。
- 性能基线（WD SN580 NVMe / btrfs，Release，1 万条，各 3 次）：审查前、机器空闲时 `full` 批 100 写 205～228 ms、批 1000 写 108～110 ms，`normal` 批 100 写 98～103 ms、批 1000 写 86～87 ms，顺序读 20～25 ms。审查修复后与修复前在同一负载下（load≈3～4）对比：写入多 25～50 ms（+15～25%，来自 payload 规范化与 `events_no_replace` 触发器），读取不变（约 27～35 ms）。复现：`dotnet …StorageKillHarness.dll bench <db> 10000 <批> [full|normal]`（不要放在 tmpfs 上）。
- 与 plan 草案的偏差（待协调者审核签名）：Abstractions 新增 `ISnapshotStore.LoadAll`、`IStorage.MaxHlc`、`EnvelopeValidator.IsJsonObject`、`CanonicalJson`、`EventEnvelope.WithCanonicalPayload`、`StorageIOException`、`Uuid7.Create/IsValid/ToByteArray`；SQLitePCLRaw 用 2.1.14（2.1.11 有高危漏洞 GHSA-2m69-gcr7-jv3q）。
- 交给后续切片：S02 打开存档后必须立即用 `IStorage.MaxHlc`（事件与保留快照中的最大 HLC）调用 `IHybridLogicalClock.Seed`，再发任何时间戳（审查修复 8，接线归 S02）。
- 踩过的坑：`/tmp` 是 tmpfs，基准不能在那里跑；python-jsonschema 的 pattern 用 `re.search`，`$` 会放过末尾换行，`check_envelopes.py` 已按 ECMA-262 处理。
- 未提交改动：无。
- 阻塞：无。建议协调者补 ADR-0003（SQLite 绑定）。
- 待真机：Quest IL2CPP 加载、写入 / 查询、强杀 20 次归 SP10，步骤见 [sp10-handoff.md](sp10-handoff.md)。

## 任务清单
按执行顺序排列，完成一项立即勾选。spec 冻结前不开始 T01 之后的任何任务。

- [x] S01-T01 契约：在 `SpatialLife.Abstractions` 落地 plan §2.1 的全部接口与类型 —— 完成标准：`make core-build` 通过，Abstractions 无包引用，协调者审核签名 · 角色：core-dev · 关联：全部 AC
- [x] S01-T02 配置：新增 plan §4 的配置项与 schema —— 完成标准：`make check-config` 通过 · 角色：主 Agent · 关联：S01-AC-17 · 前置：S01-Q4
- [x] S01-T03 Mock：`ManualClock`、`DeterministicIdGenerator`、`InMemoryStorageFactory` —— 完成标准：可被测试引用，行为满足契约 · 角色：core-dev · 关联：S01-AC-08～AC-10、AC-12
- [x] S01-T04 信封样例与 schema 校验：`schema/events/fixtures/envelope/{valid,invalid}/` 及校验接入 `make verify` —— 角色：主 Agent（脚本）+ core-dev（样例） · 关联：S01-AC-06、AC-07 · 前置：S01-Q3
- [x] S01-T05 AC 测试（预期红）：新建 `SpatialLife.Infrastructure.Tests` 与 `SpatialLife.StorageKillHarness`，覆盖 AC-01～AC-16；存储契约测试对 Mock 与 SQLite 参数化 —— 角色：test-author · 关联：S01-AC-01～AC-16
- [x] S01-T06 实现：`SystemClock`、`Uuid7Generator`、`HybridLogicalClock`、`JsonEventSerializer` —— 完成标准：AC-01～AC-07 转绿 · 角色：core-dev · 前置：S01-Q2
- [x] S01-T07 实现：`SqliteStorageFactory`（事件日志、快照、触发器、存档版本与迁移、打开时检查）—— 完成标准：AC-08～AC-16 转绿 · 角色：core-dev · 前置：S01-Q1、S01-Q4
- [x] S01-T08 依赖登记：`Directory.Packages.props`、`THIRD_PARTY.md`、asmdef 预编译引用；建议协调者补 ADR-0003（SQLite 绑定）—— 角色：主 Agent · 前置：S01-Q1、S01-Q2 获批
- [x] S01-T09 性能基线：开发机上 1 万条事件写入 / 读取耗时，记入状态卡（不作为 AC）—— 角色：core-dev
- [x] S01-T10 交给 SP10：写明在 Unity 中引用 `core/src`、运行写入 / 查询 / 强杀测试的步骤 —— 角色：core-dev · 关联：SP10
- [x] S01-T11 文档：CHANGELOG、状态卡、`make verify` 全绿 —— 角色：doc-keeper · 关联：S01-AC-17

## 执行记录
每个任务、每份回执一行，只追加不修改；harness 与模型必填（agent-collaboration.md §6，提交钩子与 CI 会检查）。

| 时间 | 任务 | 内容 | 角色 | harness | 模型 | 结果 / 提交 | 备注 |
|---|---|---|---|---|---|---|---|
| 2026-12-17 | S01 起草 | 起草 spec / plan / tasks，列出 8 项待确认 | slice-planner | claude-code | claude-opus-5-5 | 完成 · 本提交 | 只改文档，未写代码 |
| 2026-12-17 | S01 冻结 | 验收草稿；记录用户决定（Q1～Q8 全部按推荐）；`off` 改为 `disabled`；状态改为已冻结 | 主 Agent | claude-code | claude-opus-5-5 | 完成 · 本提交 | 用户：全部按推荐 |
| 2026-12-18 | S01-T01 | Abstractions 契约：Time / Ids / Events / Storage 全部类型；ArchitectureTests 新增 Abstractions 无包引用检查 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 相对 plan 草案新增 `ISnapshotStore.LoadAll`、`EnvelopeValidator.IsJsonObject`、`Uuid7.Create/Parse/IsValid/RandA/ToByteArray` |
| 2026-12-18 | S01-T02 | 新增 `runtime.storage.{sqlite_synchronous,busy_timeout_ms,integrity_check_on_open,snapshots_kept}`、`runtime.clock.hlc_max_drift_ms` 及 schema（均为 required，初稿值） | 主 Agent | claude-code | claude-opus-5-5 | 完成 · 本提交 | `make check-config` 通过 |
| 2026-12-18 | S01-T03 | Mock：`ManualClock`、`DeterministicIdGenerator`、`InMemoryStorageFactory`（校验、去重、冲突、快照保留与 SQLite 版一致） | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 行为由 T05 的契约测试对两种实现共同检验 |
| 2026-12-18 | S01-T04 | 信封样例：6 个合法（覆盖全部 source / domain 取值）、20 个非法（每个只违反一条规则）；`scripts/check_envelopes.py` + `make check-envelopes` 接入 `make verify` | 主 Agent + core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | C# 生成样例的校验（`--generated`）在 AC-07 测试接入后加入 verify |
| 2026-12-18 | S01-T08 | 依赖登记：`Directory.Packages.props`（SQLitePCLRaw.core / provider.e_sqlite3 / lib.e_sqlite3 2.1.14，Newtonsoft.Json 13.0.3）、`THIRD_PARTY.md`、Infrastructure csproj 包引用与 asmdef `precompiledReferences` | 主 Agent | claude-code | claude-opus-5-5 | 完成 · 本提交 | 提前到实现前（plan §3）；2.1.11 有已知高危漏洞 GHSA-2m69-gcr7-jv3q（NU1903），改用 2.1.14；ADR-0003 留给协调者 |
| 2026-12-18 | S01-T05 | 新建 `SpatialLife.Infrastructure.Tests`（AC-01～AC-16；存储契约测试对 Mock、SQLite full、SQLite normal 参数化）与 `SpatialLife.StorageKillHarness`（append / snapshot / bench）；Infrastructure 公开 API 先放 `NotImplementedException` 桩 | test-author | claude-code | claude-opus-5-5 | 完成 · 本提交 | 预期红：直接运行该项目 77 失败 / 25 通过（Mock 契约已绿）；两个新项目在 T07 实现转绿后再加入 slnx，保证每个提交 `make verify` 全绿 |
| 2026-12-18 | S01-T06 | 实现 `Uuid7Generator`（12 位单调计数、溢出借下一毫秒、回拨沿用上次毫秒）、`HybridLogicalClock`（计数溢出推进 wall_ms、超前超过上限拒绝）、`JsonEventSerializer`（Newtonsoft reader/writer + JObject，无反射序列化）；`SystemClock` 已在 T05 落地 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | AC-01～AC-07 转绿（54 项）；C# 生成的 60 个信封通过 `check_envelopes.py --generated`；SQLite 部分仍为桩，测试项目暂未进 slnx |
| 2026-12-18 | S01-T07 | 实现 `SqliteStorageFactory`：只读预检（头部 / 版本 / quick_check 或 integrity_check，一次写都不做）、WAL + synchronous 配置、事务内建表 v1 + 节点 ID 或按序迁移、事件表触发器、批次事务、快照同事务保留；两个测试项目加入 slnx，`make verify` 接入 `check_envelopes.py --generated` | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | AC-08～AC-16 转绿；Infrastructure.Tests 102 项全绿约 20 s；AC-13 改为每轮新文件（见计划外改动） |
| 2026-12-18 | S01-T09 | 开发机性能基线：1 万条事件分批写入 / 顺序读取，`full` 与 `normal`、批 100 与 1000 各 3 次，写进状态卡 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 用 StorageKillHarness `bench` 模式；/tmp 是 tmpfs，fsync 无代价，数据改在 NVMe 上重测 |
| 2026-12-18 | S01-T10 | 交给 SP10 的运行说明 `sp10-handoff.md`（Unity 引用 core、托管 / 原生库放置、Quest 上写入 / 查询 / 强杀 20 次的步骤与判定）；harness README | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 原生库放置与 manifest 引用留给 SP10 |
| 2026-12-18 | S01-T11 | CHANGELOG、状态卡；`make verify` 全绿（文档、配置、信封样例、core 构建与 124 项测试、C# 生成信封校验） | doc-keeper | claude-code | claude-opus-5-5 | 完成 · 本提交 | spec 状态保持“已冻结” |
| 2026-12-18 | S01 审查修复 1 | payload 规范化：Abstractions 新增 `CanonicalJson`（紧凑、数字原文、字符串统一转义、幂等）与 `EventEnvelope.WithCanonicalPayload`；Mock 与 SQLite 追加前规范化再存储 / 比较；`JsonEventSerializer` 反序列化取 payload 原文规范化，序列化也输出规范形式 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红）：`Ac09_SemanticallyEqualPayloadIsDuplicate`×3 实现、`CanonicalJsonTests`；现全绿 |
| 2026-12-18 | S01 审查修复 2 | 被拒绝打开的存档不再留下 -wal / -shm：PreCheck 在没有 -wal 时用 URI `mode=ro&immutable=1` 打开（路径做百分号编码，兼容空格、#、% 与 Windows 盘符），已有 -wal 时保持原做法 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红：目录多出 store.db-shm / -wal）：`Ac15_NewerVersionIsRefusedWithoutTouchingFile`、`Ac16_CorruptedFileIsRefusedWithoutTouchingIt` 改为断言目录文件列表不变；新增 `Ac15_RefusedOpenLeavesNoFilesForUnusualPaths` |
| 2026-12-18 | S01 审查修复 3 | schema v1（未发布，直接改）新增 `events_no_replace` BEFORE INSERT 触发器：seq 或 id 已存在即 RAISE(ABORT)，堵住 INSERT OR REPLACE / REPLACE / UPDATE OR REPLACE 绕过只追加 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红：REPLACE 成功）：`Ac11_DirectUpdateAndDeleteOnEventsFail` 增加 4 条 REPLACE 用例 |
| 2026-12-18 | S01 审查修复 4 | `Snapshot` 构造时校验 `Id.IsValid`，非法抛 `ArgumentException`（构造器共用，Mock 与 SQLite 一致） | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红）：`SnapshotWithInvalidIdIsRejected`（Mock、SQLite full、SQLite normal） |
| 2026-12-18 | S01 审查修复 5 | PreCheck 不再把所有错误包装成损坏：只有 SQLITE_CORRUPT / SQLITE_NOTADB 映射为 `StorageCorruptedException`；Abstractions 新增 `StorageIOException`，IOERR / CANTOPEN / PERM / READONLY / FULL / AUTH 映射为它，BUSY / LOCKED 仍为 `StorageBusyException` | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红：抛出的是通用 StorageException）：`UnreadableFileIsAnIoErrorNotCorruption`（Unix 权限 000；Windows 与 root 下跳过） |
| 2026-12-18 | S01 审查修复 6 | 主文件 0 字节但旁边有非空 -wal 时按损坏拒绝打开（`StorageCorruptedException`，不动任何文件），不再静默新建空存档；0 字节且无 -wal 仍视为新存档 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红）：`Ac16_EmptyMainFileWithWalIsRefused`；另加 `EmptyMainFileWithoutWalBecomesNewStore` |
| 2026-12-18 | S01 审查修复 7 | 去掉 `SqliteStorageOptions` 构造参数的默认值，调用方全部显式传入（规则 6）；更新测试、StorageKillHarness 与 sp10-handoff 示例 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红）：`StorageOptionsHaveNoDefaultValues`（反射检查构造参数） |
| 2026-12-18 | S01 审查修复 8 | HLC 下限计入快照：`IStorage.MaxHlc` = 事件与保留快照中的最大 HLC（Mock 与 SQLite 一致）；`IStorageFactory` / `IStorage` XML 文档写明打开后调用方必须用它 Seed HLC；StorageKillHarness 与 sp10-handoff 改用它；状态卡新增“交给后续切片” | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红：无此成员）：`Ac05_HlcFloorIncludesSnapshotHlc`；`Ac05_HlcAfterReopenExceedsStoredMaxEvenIfClockWentBack` 改用 `IStorage.MaxHlc` |
| 2026-12-18 | S01 审查修复 9 | AC-13 逐条断言：每条事件 payload 的 index == seq - 1，且 seq 连续；`Workloads.ReadField` 公开供测试读取 payload 字段 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 加强断言，对正确实现应为绿（已通过）；`Ac13_KilledDuringAppendKeepsWholeCommittedBatches` |
| 2026-12-18 | S01 审查修复 10 | `scripts/check_envelopes.py` 按其他脚本写法 reconfigure stdout / stderr 为 UTF-8（脚本无 subprocess，文件读取已指定 utf-8） | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | `PYTHONIOENCODING=cp1252` 下运行正常；Windows 实机未验证 |
| 2026-12-18 | S01 审查修复 11 | 强杀测试启动子进程时优先用环境变量 `DOTNET_HOST_PATH`（dotnet test 会设置），取不到再回退到 PATH 中的 `dotnet` | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | `Ac13`、`Ac14` 通过（见本提交的 make verify） |
| 2026-12-18 | S01 审查修复 12 | 从 Abstractions 删除没有调用方的 `Uuid7.RandA`、`Uuid7.Parse`；Mock 快照在保存和读取时都做防御性拷贝 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补测试（红：Mock 失败，SQLite 通过）：`SnapshotPayloadIsNotSharedWithCaller` |
| 2026-12-18 | S01 审查顺手项 | type 正则改为 `\\z` 结尾（.NET 的 `$` 会匹配末尾换行之前）；`check_envelopes.py` 的 pattern 按 ECMA-262 语义检查（结尾 `$` 视为 `\\Z`），两侧一致；新增非法样例 `type_trailing_newline`、`id_trailing_newline` | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 先补样例（红：Python 两个都放行，C# 放行 type）；`Ac06_InvalidFixtureIsRejected`、`make check-envelopes` |
| 2026-12-18 | S01 审查收尾 | 状态卡与 CHANGELOG 更新；修复前后同负载下的性能对比写入状态卡；`make verify` 全绿 | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | spec 未改，状态保持“已冻结” |

## 计划外改动
执行中新发现的小改动或 bug，注明原因。

- 2026-12-18 · AC-13 强杀测试原先 20 轮共用一个库，库涨到约 80 万条后每轮全量复核使测试耗时约 50 s；改为每轮新文件（约 1 s/轮）。重开已有存档的路径由 AC-14（共用一个逐轮增长的库）覆盖。
- 2026-12-18 · 审查修复 1（协调者决定，源自审查）：payload“内容相同”按规范形式判定——紧凑、数字 token 保留原文（`1.10` ≠ `1.1`，不丢精度）、字符串统一转义，规范化幂等；所有事件日志追加前规范化后存储和比较，`Deserialize` 产出同一形式。为让 Mock 与 SQLite 共用同一实现，规范化器放在 Abstractions（`CanonicalJson`，无依赖），而不是只放在 Infrastructure。
- 2026-12-18 · 审查修复 8（协调者决定，源自审查）：HLC 下限由存储层提供，取事件和快照中的最大 HLC（`IStorage.MaxHlc`），快照的 HLC 也计入；打开后用它 Seed HLC 由调用方负责，接线归 S02。
