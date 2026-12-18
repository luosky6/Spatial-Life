# S02 运行时与配置 — 任务（tasks）

> 状态：已冻结 · 更新：2026-12-18 · 关联：S02 · 规格：`./spec.md` · 方案：`./plan.md`

## 当前状态（每次停下前更新；跨会话交接只看这里）
- 进度：spec 已冻结（2026-12-18，分支 `claude/s02-spec-16bb1b`）；T00 完成；T02 完成（分支 `claude/s02-t02-config-1436ec`，待验收）；T01 进行中，其余未开始。
- 已定决定：S02-Q1～Q13 全部按推荐（用户 2026-12-18，spec §9）；Q2 YamlDotNet、Q4 改 `check_config.py`、Q12 新键与初稿值、Q13 plan §2 契约均已批准，在 T01～T03 落地。
- 接手须知：S01 交给 S02 的义务——打开存档后先用 `IStorage.MaxHlc` 调用 `IHybridLogicalClock.Seed`，再发任何时间戳（由 `RuntimeHost` 负责，AC-10）。
- 踩过的坑：无。
- 未提交改动：无。
- 阻塞：无，可以开始 T01。
- 待真机：AC-18 归 SP10（台式机），步骤在 T10 写入 sp10-handoff.md。

## 任务清单
按执行顺序排列，完成一项立即勾选。spec 冻结前不开始 T01 之后的任何任务。机器：nb = 笔记本，pc = 台式机。

- [x] S02-T00 起草 spec / plan / tasks —— 角色：slice-planner · T1 · nb
- [ ] S02-T01 契约：在 Abstractions 落地 plan §2.1～2.3 —— 完成标准：`make core-build` 通过，Abstractions 无包引用，协调者审核签名 · 角色：core-dev · T1 · nb · 前置：Q13 · 关联：全部 AC
- [x] S02-T02 配置：plan §2.4 的新键、schema 与 `dev` 档覆盖 —— 完成标准：`make check-config` 通过 · 角色：主 Agent · T2 · nb · 前置：Q12 · **需 Opus 审查（schema）** · 可与 T01 并行
- [ ] S02-T03 依赖登记：YamlDotNet（`Directory.Packages.props`、`THIRD_PARTY.md`、csproj、asmdef）；`check_config.py` 的 YAML 1.1 布尔词检查 —— 角色：主 Agent · T2 · nb · 前置：Q2、Q4 · 可与 T01 并行
- [ ] S02-T04 AC 测试（预期红）：新建 `SpatialLife.Runtime.Tests` 与强杀子进程程序，覆盖 AC-01～AC-16 —— 角色：test-author · T2 · nb · 前置：T01 · 可与 T05～T07 并行（只改 `core/tests/`）
- [ ] S02-T05 实现 A：配置加载、合并、schema 子集校验、`FileSystemConfigSource`、`InMemoryConfigSource` —— 完成标准：AC-01～AC-05 转绿 · 角色：core-dev · T2 · nb · 前置：T01、T03 · 改 `Infrastructure/Config/` 与 Mock 中对应文件 · 可并行
- [ ] S02-T06 实现 B：`EnvironmentSecretStore`、日志脱敏、`InMemorySecretStore` —— 完成标准：AC-06、AC-08（脱敏部分）转绿 · 角色：core-dev · T2 · nb · 前置：T01 · 改 `Infrastructure/Secrets/` 与 Mock 中对应文件 · **需 Opus 审查（隐私 / 密钥）** · 可并行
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

## 计划外改动
执行中新发现的小改动或 bug，注明原因。
| 2026-12-18 | S02-T02 | 新增 4 个 runtime 键（secrets.store、event_bus.max_events_per_pump、scheduler.main_lane_budget_ms、shutdown_timeout_ms）、schema 与 dev 档覆盖 | 主 Agent | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 默认值全为初稿（已并入 Q-004）；需 Opus 审查 schema |
