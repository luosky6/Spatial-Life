# S02 运行时与配置 — 任务（tasks）

> 状态：已冻结 · 更新：2026-12-18 · 关联：S02 · 规格：`./spec.md` · 方案：`./plan.md`

## 当前状态（每次停下前更新；跨会话交接只看这里）
- 进度：T00～T03、T05～T07 完成；T04 部分完成（AC-01～06、AC-08 脱敏部分、AC-11、AC-12 已写并全绿，测试项目已并入 slnx；AC-07、AC-08 全链路、AC-09、AC-10、AC-13～16 要 `RuntimeHost`，留给 T08）。分支 `claude/s02-impl-a-893954`；T08 起未开始。
- 已定决定：S02-Q1～Q13 全部按推荐（用户 2026-12-18）。T01 偏差①～⑥与补充约定已由协调者审核通过（`IModule.Stop` 注释已改为“最终快照之后”）。
- 接手须知：S01 交给 S02 的义务——打开存档后先用 `IStorage.MaxHlc` 调用 `IHybridLogicalClock.Seed`，再发任何时间戳（`RuntimeHost`，AC-10）。关闭顺序：停止接收 → 排空事件 → `CancelAll` + `WaitForIdle(shutdown_timeout_ms)` → 再 `Pump` 一次投递取消结果 → 最终快照 → 逆序 `Stop` → `EventBus.Stop`/`Scheduler.Stop` → 关闭存档。
- 自行决定的行为（待协调者审核）：① 追加失败：I/O 等瞬时错误，批次留在队列、记 Error、从 `Pump` 重抛，下次重试；ID 冲突/信封非法则逐条重试，坏的进 `EventBus.Rejected` 并记 Error，好的照常落盘分发。② `max_concurrent_background`=0：`RunBackground` 抛 `InvalidOperationException`（不改 schema，不静默挂起）。③ 超时从任务开始执行时计，由 `Pump` 检测；超时/取消的任务占用并发名额直到工作函数返回；`onComplete` 恰好一次。④ 一次 `Pump` 内主队列只跑 `Pump` 开始时已入队的项，预算用完后停（至少跑一项）；`Pump` 期间发布的事件留到下次。⑤ 订阅者看到的是存档中的规范化信封（`WithCanonicalPayload`）。
- 密钥环境变量映射：`SPATIALLIFE_SECRET_<GROUP>_<NAME>`，字母大写，`.`、`-`、`_` 一律变 `_`，所以映射不是一一对应（`a.b/c`、`a-b/c`、`a_b/c`、`a/b_c` 都得 `A_B_C`）。同一个存储里先后解析两个不同引用落到同名变量时抛 `InvalidOperationException`（消息只含引用与变量名），另提供 `FindCollisions` 让 `RuntimeHost` 启动时一次性检查；空值等同未设。日志脱敏：`Log` 对整条日志（类别、消息、异常含内层）替换已登记密钥值；`RedactingSecretStore` 在解析时登记。Base64/URL 编码后的副本不会被识别。
- 配置：YAML 标量按 YAML 1.2 核心规则解析（十进制整数、带小数点的浮点；`007`、`1_000`、`1e3` 按字符串），PyYAML 对这几种写法与此不同，现有配置文件未用到；拒绝锚点、别名、标签、重复键、多文档、嵌套超 32 层。`check_config.py` 新增 `--fixtures` 与重复键检查；`make check-config` 仍只跑常规模式，`--fixtures` 由协调者决定是否并入 Makefile（我没有改 Makefile）。
- 踩过的坑：xUnit 分析器禁止测试中阻塞等待（`Task.Wait`），用 `Spin.Join`；`Mark.Line` 是 `long`。
- 待真机：AC-18 归 SP10（台式机），步骤在 T10 写入 sp10-handoff.md。
- 未提交改动：无。阻塞：无。T08 需 Opus 审查（存档打开、快照恢复、密钥接线）；T06 需 Opus 审查（隐私/密钥）。

## 任务清单
按执行顺序排列，完成一项立即勾选。spec 冻结前不开始 T01 之后的任何任务。机器：nb = 笔记本，pc = 台式机。

- [x] S02-T00 起草 spec / plan / tasks —— 角色：slice-planner · T1 · nb
- [x] S02-T01 契约：在 Abstractions 落地 plan §2.1～2.3 —— 完成标准：`make core-build` 通过，Abstractions 无包引用，协调者审核签名 · 角色：core-dev · T1 · nb · 前置：Q13 · 关联：全部 AC
- [x] S02-T02 配置：plan §2.4 的新键、schema 与 `dev` 档覆盖 —— 完成标准：`make check-config` 通过 · 角色：主 Agent · T2 · nb · 前置：Q12 · **需 Opus 审查（schema）** · 可与 T01 并行
- [x] S02-T03 依赖登记：YamlDotNet（`Directory.Packages.props`、`THIRD_PARTY.md`、csproj、asmdef）；`check_config.py` 的 YAML 1.1 布尔词检查 —— 角色：主 Agent · T2 · nb · 前置：Q2、Q4 · 可与 T01 并行
- [ ] S02-T04（部分完成：AC-01～06、08 脱敏部分、11、12 的测试已写，AC-07、08 全链路、09、10、13～16 留给 T08；完成标准与实现落地后才加入 slnx）AC 测试（预期红）：新建 `SpatialLife.Runtime.Tests` 与强杀子进程程序，覆盖 AC-01～AC-16 —— 角色：test-author · T2 · nb · 前置：T01 · 可与 T05～T07 并行（只改 `core/tests/`）
- [x] S02-T05 实现 A：配置加载、合并、schema 子集校验、`FileSystemConfigSource`、`InMemoryConfigSource` —— 完成标准：AC-01～AC-05 转绿 · 角色：core-dev · T2 · nb · 前置：T01、T03 · 改 `Infrastructure/Config/` 与 Mock 中对应文件 · 可并行
- [x] S02-T06 实现 B：`EnvironmentSecretStore`、日志脱敏、`InMemorySecretStore` —— 完成标准：AC-06、AC-08（脱敏部分）转绿 · 角色：core-dev · T2 · nb · 前置：T01 · 改 `Infrastructure/Secrets/` 与 Mock 中对应文件 · **需 Opus 审查（隐私 / 密钥）** · 可并行
- [x] S02-T07 实现 C：`EventBus`、`Scheduler`、快照定时、日志输出端、`RecordingLog` —— 完成标准：AC-11、AC-12 转绿 · 角色：core-dev · T2 · nb · 前置：T01 · 改 `Infrastructure/{Runtime,Observability}/` 与 Mock 中对应文件 · 可并行
- [ ] S02-T08 实现 D：`RuntimeHost` 组装根（启动 / 恢复 / 停止顺序、HLC 播种）、`RuntimeOptions` / `ProvidersOptions`、五个引擎占位模块 —— 完成标准：AC-07～AC-10、AC-13～AC-16 转绿 · 角色：core-dev · T1 · nb · 前置：T05～T07 · **需 Opus 审查（存档打开、快照恢复、密钥接线）**
- [ ] S02-T09 架构与配置检查：`make verify` 全绿（AC-17）；按 Q3 建议协调者补 ADR（C# 端 schema 子集校验） —— 角色：主 Agent · T2 · nb
- [ ] S02-T10 交给 SP10：在 `S01-event-store/sp10-handoff.md` 追加 S02 部分（YamlDotNet 放置、`IConfigSource` 在 Unity 中的提供方式、AC-18 步骤与判定） —— 角色：core-dev · T2 · nb（写）→ pc（执行 DT）
- [ ] S02-T11 文档：`configuration.md`（Options 绑定、第 4 层与热更新的决定）、CHANGELOG、状态卡、`slices/README.md` 中 S02 的状态与内容 —— 角色：doc-keeper · T3 · nb

## 执行记录
每个任务、每份回执一行，只追加不修改；harness 与模型必填（agent-collaboration.md §6，提交钩子与 CI 会检查）。

| 时间 | 任务 | 内容 | 角色 | harness | 模型 | 结果 / 提交 | 备注 |
|---|---|---|---|---|---|---|---|
| 2026-12-18 | S02-T00 | 起草 spec / plan / tasks，列出 13 项待确认（S02-Q1～Q13） | slice-planner | claude-code | claude-opus-5-5 | 完成 · 本提交 | 只改文档，未动待批准文件 |
| 2026-12-18 | S02-T00 | 写回用户决定（Q1～Q13 全部按推荐）并冻结 spec / plan / tasks；更新 slices/README 与 open-questions | slice-planner | claude-code | claude-opus-5-5 | 完成 · 本提交 | 用户：全部按推荐；只改文档 |
| 2026-12-18 | S02-T01 | 在 Abstractions 落地 plan §2.1～2.3：`Config/`（IConfigSection、IConfigSource、ConfigDocument、ConfigError、ConfigException）、`Secrets/`（SecretRef、ISecretStore、SecretUnavailableException）、`Runtime/`（IEventBus、IScheduler、BackgroundResult/Status、IModule、IModuleContext、IStatefulComponent、ILog、LogLevel） | core-dev | claude-code | claude-opus-5-5 | 完成 · 本提交 | 无实现、无测试；偏差见状态卡，待协调者审核 |
| 2026-12-18 | S02-T02 | 新增 4 个 runtime 键（secrets.store、event_bus.max_events_per_pump、scheduler.main_lane_budget_ms、shutdown_timeout_ms）、schema 与 dev 档覆盖 | 主 Agent | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 默认值全为初稿（已并入 Q-004）；需 Opus 审查 schema |
| 2026-12-22 | S02-T01 | 合并 T01/T02 分支；更正 `IModule.Stop` 注释顺序（最终快照之后、逆序 Stop、再关闭存档，与 spec §3 / plan §1 一致） | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 其余契约注释无同类说法 |
| 2026-12-22 | S02-T03 | YamlDotNet 18.1.2 登记（Directory.Packages.props、THIRD_PARTY.md、Infrastructure csproj / asmdef）；`check_config.py` 增加未加引号 YAML 1.1 布尔词检查与 `--fixtures`；新增共享非法样例 `core/tests/fixtures/config-invalid/` | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 18.1.2 已修复唯一已知公告 GHSA-r5w3-c3gf-w53h |
| 2026-12-22 | S02-T04 | 新建 `SpatialLife.Runtime.Tests`（暂不加入 slnx）：ConfigTests（AC-01～05 + 共享非法样例）、SecretTests（AC-06、AC-08 脱敏部分）、EventBusTests（AC-11 + 追加失败）、SchedulerTests（AC-12 + 竞态 + 快照定时）；全部预期红（实现类型尚不存在，编译失败） | test-author | claude-code | claude-sonnet-5-5 | 部分完成 · 本提交 | 依赖 RuntimeHost 的 AC 留给 T08 |
| 2026-12-22 | S02-T05 | 配置加载：`ConfigLoader`、`YamlConfigReader`（YamlDotNet 解析事件，拒绝锚点/别名/标签/重复键/多文档/过深嵌套）、`FileScanner`、`SchemaValidator`（子集，遇未支持关键字报错，汇总全部错误）、`FileSystemConfigSource`、Mock 的 `InMemoryConfigSource`；`check_config.py` 增加重复键检查；ConfigTests 44 项全绿 | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 测试项目尚未并入 slnx（T07 完成后再并入） |
| 2026-12-22 | S02-T06 | 密钥：`EnvironmentSecretStore`（`SPATIALLIFE_SECRET_<GROUP>_<NAME>`，`. - _` 均映射为 `_`，不同引用映射到同名变量时抛错并提供 `FindCollisions`）、`SecretStoreExtensions.Resolve`、`SecretRedactor`、`RedactingSecretStore`、`Log`（整条日志含各层异常脱敏）；Mock 的 `InMemorySecretStore`、`RecordingLog`；SecretTests 21 项全绿 | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 需 Opus 审查（隐私 / 密钥）；RecordingLog 提前到本提交，因为测试要用 |
| 2026-12-22 | S02-T07 | `EventBus`（先批量落盘再分发、重复不分发、处理器隔离、追加失败不丢事件、`Rejected`）、`Scheduler`（主队列预算、后台任务超时/取消/并发上限、`onComplete` 恰好一次）、`SnapshotTimer`；Runtime.Tests 并入 slnx，96 项全绿，连续 20 遍稳定 | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 行为决定见状态卡 |
| 2026-12-22 | S02-T05 | 审查修复一：M2 疑似密钥的键换成 `<redacted-key>`（C# 与 Python）；S1 `check_config.py` 不输出配置值；S4～S6 严格 UTF-8、读文件错误与空 defaults 转为 ConfigException；S10 歧义写法两端统一要求加引号，Python 端拒绝锚点/别名/标签/`<<`；S11 疑似密钥正则同步；S13 保留自有限制错误的原因；S12 `SecretRedactor` 先找区间再合并替换，短密钥告警；Makefile `check-config` 加 `--fixtures` | core-dev | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 协调者批准改 `check_config.py` 与 Makefile（范围见协调者来信） |

## 计划外改动
执行中新发现的小改动或 bug，注明原因。
- 2026-12-22 协调者决定，源自审查：S10 歧义写法（前导零整数、下划线数字、0x/0b/0o、六十进制、日期时间戳、.inf/.nan、指数、超出 long 的整数、单独的 `=`）在 C# 与 `check_config.py` 两端都报“请加引号”，Python 端同时拒绝锚点、别名、显式标签与 `<<`。此前状态卡写的“按 YAML 1.2 核心规则解析”作废，以此条为准。
