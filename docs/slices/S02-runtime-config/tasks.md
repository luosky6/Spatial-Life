# S02 运行时与配置 — 任务（tasks）

> 状态：已冻结 · 更新：2026-12-18 · 关联：S02 · 规格：`./spec.md` · 方案：`./plan.md`

## 当前状态（每次停下前更新；跨会话交接只看这里）
- 进度：spec 已冻结（2026-12-18，分支 `claude/s02-spec-16bb1b`）；T00 完成；T01 契约已落地（分支 `claude/s02-t01-contracts-fe4681`，协调者已审核）；T02 完成（分支 `claude/s02-t02-config-1436ec`，协调者已审核）；两者已合入本分支，T03～T07 由 s02-impl-a 执行中。
- 已定决定：S02-Q1～Q13 全部按推荐（用户 2026-12-18，spec §9）；Q2 YamlDotNet、Q4 改 `check_config.py`、Q12 新键与初稿值、Q13 plan §2 契约均已批准，在 T01～T03 落地。
- 接手须知：S01 交给 S02 的义务——打开存档后先用 `IStorage.MaxHlc` 调用 `IHybridLogicalClock.Seed`，再发任何时间戳（由 `RuntimeHost` 负责，AC-10）。
- 与 plan 草案的偏差（T01，待协调者审核）：① `ConfigError` 增加可选 `int? Line`（YAML 语法错误要指出行号，spec §7），构造参数 `(file, keyPath, message, line = null)`；② `ConfigException` 增加单条错误的构造函数，不保存内部异常（解析器异常可能引用文档原文）；③ `SecretRef` 增加 `IsValid`（`default` 为无效）、`Scheme` 常量、`IEquatable` 与 `==`/`!=`（用作字典键），`TryParse` 参数为 `string?`；④ `ISecretStore.TryResolve` 的 out 参数加 `[MaybeNullWhen(false)]`（可空分析）；⑤ `ConfigDocument`、`ConfigError`、`BackgroundResult`、`SecretUnavailableException` 补了构造函数与参数校验；⑥ 注释按 coding.md §1 用英文，而不是派发单要求的中文（coding.md 是权威出处，且与现有 Abstractions 一致）。
- 补充的约定（plan 未写明，已写进 XML 注释）：`Publish`/`Enqueue`/`RunBackground` 可从任意线程调用，只入队；停止后抛 `InvalidOperationException`（spec §7“运行时已停止”）；`Publish` 对非法信封立即抛 `EnvelopeValidationException`；`Subscribe` 按 `Type` 的序数前缀匹配，空串匹配全部；`IModuleContext` 在构造模块前创建并由组装根传给模块构造函数，`RegisterStateful` 只在构造阶段（第一个 `Start` 之前）有效，之后抛 `InvalidOperationException`，重复 `ComponentId` 抛 `ArgumentException`；`RunBackground` 的 `onComplete` 恰好调用一次，超时/取消后到达的结果丢弃；`ILog.Write` 不抛异常。
- 踩过的坑：无。
- 未提交改动：无。
- 阻塞：无；T04～T07 可在协调者审核 T01 签名后开始。
- 待真机：AC-18 归 SP10（台式机），步骤在 T10 写入 sp10-handoff.md。

## 任务清单
按执行顺序排列，完成一项立即勾选。spec 冻结前不开始 T01 之后的任何任务。机器：nb = 笔记本，pc = 台式机。

- [x] S02-T00 起草 spec / plan / tasks —— 角色：slice-planner · T1 · nb
- [x] S02-T01 契约：在 Abstractions 落地 plan §2.1～2.3 —— 完成标准：`make core-build` 通过，Abstractions 无包引用，协调者审核签名 · 角色：core-dev · T1 · nb · 前置：Q13 · 关联：全部 AC
- [x] S02-T02 配置：plan §2.4 的新键、schema 与 `dev` 档覆盖 —— 完成标准：`make check-config` 通过 · 角色：主 Agent · T2 · nb · 前置：Q12 · **需 Opus 审查（schema）** · 可与 T01 并行
- [x] S02-T03 依赖登记：YamlDotNet（`Directory.Packages.props`、`THIRD_PARTY.md`、csproj、asmdef）；`check_config.py` 的 YAML 1.1 布尔词检查 —— 角色：主 Agent · T2 · nb · 前置：Q2、Q4 · 可与 T01 并行
- [ ] S02-T04（部分完成：AC-01～06、08 脱敏部分、11、12 的测试已写，AC-07、08 全链路、09、10、13～16 留给 T08；完成标准与实现落地后才加入 slnx）AC 测试（预期红）：新建 `SpatialLife.Runtime.Tests` 与强杀子进程程序，覆盖 AC-01～AC-16 —— 角色：test-author · T2 · nb · 前置：T01 · 可与 T05～T07 并行（只改 `core/tests/`）
- [x] S02-T05 实现 A：配置加载、合并、schema 子集校验、`FileSystemConfigSource`、`InMemoryConfigSource` —— 完成标准：AC-01～AC-05 转绿 · 角色：core-dev · T2 · nb · 前置：T01、T03 · 改 `Infrastructure/Config/` 与 Mock 中对应文件 · 可并行
- [x] S02-T06 实现 B：`EnvironmentSecretStore`、日志脱敏、`InMemorySecretStore` —— 完成标准：AC-06、AC-08（脱敏部分）转绿 · 角色：core-dev · T2 · nb · 前置：T01 · 改 `Infrastructure/Secrets/` 与 Mock 中对应文件 · **需 Opus 审查（隐私 / 密钥）** · 可并行
- [ ] S02-T07 实现 C：`EventBus`、`Scheduler`、快照定时、日志输出端、`RecordingLog` —— 完成标准：AC-11、AC-12 转绿 · 角色：core-dev · T2 · nb · 前置：T01 · 改 `Infrastructure/{Runtime,Observability}/` 与 Mock 中对应文件 · 可并行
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

## 计划外改动
执行中新发现的小改动或 bug，注明原因。
