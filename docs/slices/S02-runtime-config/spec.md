# S02 运行时与配置 — 规格（spec）

> 状态：已冻结 · 更新：2026-12-18 · 关联：FR-12、FR-13（密钥部分）、ADR-0002、ADR-0004、Q-003、Q-004、S01 · SPEC §3.1、§9.1、§12、§15
> 里程碑：M1 · 依赖切片：S01 · 依赖验证项：SP10（仅真机部分：Quest 上 IL2CPP 解析 YAML 并启动运行时，不在本切片验收）

## 1. 目标

让 core 能**按配置档启动成一个完整的运行时**：读取分层配置（defaults → profile → local）并在启动时严格校验，解析 `secret://` 密钥引用，按 `runtime.modules` 开关和 `providers.*.default` 组装模块与 Provider，打开 S01 的存档并播种 HLC，提供进程内事件总线、单队列调度器（含取消与超时）、定时快照与恢复、最小日志。完成后，`dev` 配置档在没有设备、没有 API Key、没有网络的情况下能跑通“启动 → 事件进出总线并落盘 → 快照 → 停止 → 重启恢复”的 Mock 全链路，后续切片（S03、S04、S05、S11）只需实现模块和 Provider，挂到这条链路上。

## 2. 非目标

- 各引擎的业务逻辑与各自的 Options 类（`cognition.*`、`permissions.*`、`life.*` 等由消费它们的切片绑定和执行）。S02 只保证这些 section 能加载、通过校验，并以只读配置视图交给对应模块。FR-12 中“自主程度、主动交互频率、资产权限、外部工具权限、模型预算”的**生效**分别归 S05、S10、S11。
- 运行时设置层（第 4 层，用户在应用内修改并存入 State Store）的持久化与设置界面，以及配置热更新：见 S02-Q5。
- Android Keystore、Windows DPAPI 两种平台密钥存储的实现，以及用户在头显上录入 Key 的界面：见 S02-Q6。
- 真实 Provider（DeepSeek 归 S05，ASR / TTS 归 S06）；Compute Router、背压、多后端调度、Sync Transport、租约（SPEC §3.1 推迟到 M2+）。
- Token 计量（归 S05，接在 S02 的日志与计量接口上）；存档备份 `backups_kept`（归 S12，见 S01-Q6）。
- 独立的宿主程序（控制台 / 后台服务）：PC 运行时归 M2；S02 的宿主就是测试与 Unity。
- 在 Quest（Unity IL2CPP）上运行：归 SP10，S02 只交付可直接使用的产物与说明。

## 3. 用户场景

使用者是开发者和后续切片（不是终端用户）。

1. 开发者在笔记本上运行 `dev` 配置档的集成测试：无设备、无 Key、无网络，运行时启动、组装全部 Mock、跑一轮事件并正常停止。
2. 开发者在 `config/local/local.yaml` 里拼错一个键（或把 `log_level` 写成 `verbose`）：运行时启动失败，一次性列出所有错误（文件、键路径、原因），不启动任何模块；`make check-config` 给出同样的结论。
3. 开发者切到 `quest-lite` 配置档但没有设置 DeepSeek Key：启动失败，错误中写明缺少的引用 `secret://deepseek/api_key`，不写任何值，也不悄悄改用 Mock（S02-Q7）。
4. 运行时运行中被强杀：重启后打开存档 → 用 `IStorage.MaxHlc` 播种 HLC → 每个有状态组件从最近快照恢复并回放之后的事件 → 状态与强杀前最后一次提交一致。

```mermaid
flowchart LR
  A[宿主：Unity / 测试] -->|配置源、数据目录、平台密钥存储| B[加载并合并配置]
  B --> C{schema 校验}
  C -- 有错 --> X[启动失败，列出全部错误]
  C -- 通过 --> D[解析已选 Provider 的 secret:// 引用]
  D -- 缺失 --> X
  D --> E[打开存档 → Seed HLC]
  E --> F[按开关构造模块与 Provider]
  F --> G[快照恢复 + 回放]
  G --> H[启动模块，进入 Pump 循环]
  H --> I[停止：最终快照，逆序停止模块，关闭存档]
```

## 4. 契约

签名草案见 [plan.md](plan.md) §2。Abstractions 契约（S02-Q13）、新配置项与 schema（S02-Q12）、YamlDotNet（S02-Q2）、`check_config.py` 的修改（S02-Q4）已于 2026-12-18 获用户批准，在实现任务中落地。

| 类型 | 名称 | 位置 | 新增 / 修改 |
|---|---|---|---|
| Abstractions 接口 / 类型 | `IConfigSection`（只读配置视图）、`ConfigException` / `ConfigError`、`IConfigSource`（配置层的文本来源） | `core/src/SpatialLife.Abstractions/Config/` | 新增（已批准，S02-Q13） |
| Abstractions 接口 / 类型 | `SecretRef`、`ISecretStore`、`SecretUnavailableException` | `core/src/SpatialLife.Abstractions/Secrets/` | 新增（已批准，S02-Q13） |
| Abstractions 接口 | `IEventBus`、`IScheduler`（含 `BackgroundResult`）、`IModule`、`IModuleContext`、`IStatefulComponent`、`ILog`、`LogLevel` | `core/src/SpatialLife.Abstractions/Runtime/` | 新增（已批准，S02-Q13） |
| Infrastructure 实现 | 配置加载 / 合并 / 校验、`EnvironmentSecretStore`、`EventBus`、`Scheduler`、日志脱敏 | `core/src/SpatialLife.Infrastructure/` | 新增 |
| Runtime 实现 | `RuntimeHost`（组装根、启动 / 停止顺序）、`RuntimeOptions` / `ProvidersOptions` 绑定 | `core/src/SpatialLife.Runtime/` | 新增 |
| 引擎占位 | 五个引擎各一个空 `IModule`，只用于验证开关和生命周期（S02-Q11） | 各引擎程序集 | 新增 |
| Mock 实现 | `InMemorySecretStore`、`InMemoryConfigSource`、`RecordingLog` | `core/src/SpatialLife.Providers.Mock/` | 新增 |
| 配置项 | `runtime.secrets.store`、`runtime.event_bus.max_events_per_pump`、`runtime.scheduler.main_lane_budget_ms`、`runtime.shutdown_timeout_ms` | `config/defaults/runtime.yaml` + `schema/config/runtime.schema.json` | 新增（已批准，S02-Q12） |
| 新依赖 | YamlDotNet（MIT），只用于 Infrastructure | `core/Directory.Packages.props`、`THIRD_PARTY.md` | 新增（已批准，S02-Q2） |
| 事件 | 不新增领域事件；运行时自身不发生命周期事件（S02-Q10） | `schema/events/` | 不变 |

## 5. 数据与状态

- **配置**：启动时合并为一棵不可变的树，运行期间不变（S02-Q5）。配置不写入存档；存档里只记录事件和快照。
- **密钥**：只在组装 Provider 时按需解析，值只交给需要它的 Provider 构造参数，不进入配置树、日志、事件、快照或异常消息。
- **存档**：沿用 S01 的 SQLite 存档，路径为宿主给出的数据目录 + `runtime.storage.database_file`。S02 不改存档格式、不新增表、不改 schema 版本。
- **快照**：每个有状态组件（`IStatefulComponent`）以自己的组件 ID 保存快照（S01 的 `ISnapshotStore`），间隔 `runtime.storage.snapshot_interval_s`，停止时再存一次。
- **事件**：总线上的事件都是 S01 的 `EventEnvelope`，来源、状态域、HLC 由发布方填写，总线负责落盘与分发（S02-Q10）。

## 6. 权限与隐私

- 密钥：配置里只允许 `secret://<group>/<name>`；加载器拒绝明文（schema 的 `pattern` 已有，加载器另做“疑似 Key”扫描，与 `check_config.py` 一致）。错误、日志里只出现引用，不出现值。
- 日志：`privacy.log_redaction: true` 时，日志写出前对已解析过的密钥值做替换；任何级别都不打印配置树中的密钥字段。
- 不涉及图像、音频、上传；不新增权限项。`permissions.*` 的执行归后续切片。
- 涉及密钥处理的任务需要 Opus 审查（tasks.md 标注）。

## 7. 失败与边界场景

| 场景 | 期望行为 |
|---|---|
| defaults 缺键、profile / local 出现 defaults 中没有的键 | 启动失败，列出文件与键路径 |
| 值违反 schema（类型、枚举、范围、`const`、`additionalProperties`） | 启动失败，一次列出全部错误，而不是遇到第一个就停 |
| YAML 语法错误 | 启动失败，指出文件和行号 |
| 未加引号的 `on` / `off` / `yes` / `no` | 报错并提示加引号或改用 `disabled`（S02-Q4）；`check_config.py` 同样报错 |
| 选中的 Provider 需要的密钥不存在 | 启动失败，错误写明引用，不写值，不回退到 Mock（S02-Q7） |
| 未选中的 Provider 的密钥不存在 | 不解析、不报错（例如 `dev` 档不需要任何环境变量） |
| `runtime.secrets.store: platform` 但宿主没有注入平台密钥存储 | 启动失败，提示宿主未提供 |
| 存档版本过高 / 损坏 / 被占用 | 沿用 S01 的类型化错误，启动失败，不动文件 |
| 某个模块 `Start` 抛错 | 启动失败；已启动的模块逆序停止，存档关闭 |
| 事件处理器抛错 | 记录日志，其他订阅者照常收到；该事件已落盘，不回滚 |
| 后台任务超时 | 通过取消令牌取消，结果标为超时，记录日志；不阻塞主队列 |
| 停止超过 `runtime.shutdown_timeout_ms` | 不再等待未结束的后台任务；最终快照和关闭存档仍要完成 |
| 运行中被强杀 | 重启后从最近快照恢复并回放之后的事件，状态与最后一次提交一致 |
| 停止后再次调用 `Pump` / `Publish` | 抛出明确的“运行时已停止”错误 |

## 8. 验收用例

除特别注明外，验证方式均为 `make core-test` 中的自动测试（新测试项目 `SpatialLife.Runtime.Tests`，时间用 `ManualClock` 驱动）。

| ID | Given | When | Then | 验证方式（自动测试 / DT） |
|---|---|---|---|---|
| S02-AC-01 | 仓库中的 defaults 与三个配置档（`dev`、`quest-lite`、`pc-full`），可选的 local 覆盖 | 用 C# 加载器分别加载 | 全部通过校验（与 `make check-config` 结论一致）；合并结果符合“对象按键深度合并，标量和数组整体替换”，用各档的差异键逐个断言 | 自动测试 |
| S02-AC-02 | profile 或 local 中有 defaults 里没有的键 | 加载 | 失败；错误包含文件名和完整键路径；不构造任何模块 | 自动测试 |
| S02-AC-03 | 一个覆盖文件同时含多处违规（枚举外的值、越界数字、类型不符、改动 `const` 项如 `respect_user_locks: false`） | 加载 | 失败，一次返回全部错误，每条带键路径与原因 | 自动测试 |
| S02-AC-04 | 某个 `api_key` 写成明文（不是 `secret://`），或任意配置值形如真实 Key | 加载 | 失败；错误消息与日志中不包含该明文 | 自动测试 |
| S02-AC-05 | 覆盖文件中有未加引号的 `off` / `on` / `yes` / `no` | 加载 | 失败并提示加引号或换词（S02-Q4），且与 `check_config.py` 结论一致 | 自动测试 |
| S02-AC-06 | `EnvironmentSecretStore`；环境变量 `SPATIALLIFE_SECRET_DEEPSEEK_API_KEY` 已设 / 未设 | 解析 `secret://deepseek/api_key`；解析格式错误的引用 | 已设：返回值；未设：`SecretUnavailableException`，消息只含引用；格式错误：拒绝 | 自动测试 |
| S02-AC-07 | `quest-lite` 档（LLM 选 DeepSeek），未提供 Key；`dev` 档，未设置任何 `SPATIALLIFE_SECRET_*` | 启动运行时 | `quest-lite`：启动失败，错误写明 `secret://deepseek/api_key`，没有回退到 Mock；`dev`：正常启动 | 自动测试 |
| S02-AC-08 | 一个测试用 Provider 需要密钥，密钥值为特征串 | 启动、发布事件、写快照、停止，并在过程中让该 Provider 抛错 | 日志、存档文件字节、快照、异常消息中都找不到该特征串 | 自动测试 |
| S02-AC-09 | `runtime.modules` 中关闭若干模块；`providers.*.default` 选 Mock | 启动运行时 | 关闭的模块没有被构造（构造计数为 0）；开启的模块按固定顺序启动、逆序停止；选中的 Provider 是 Mock 实现 | 自动测试 |
| S02-AC-10 | 存档中最大 HLC 为 H（含快照），系统时钟已回拨到 H 之前 | 启动运行时并发布第一个事件 | 该事件的 HLC 大于 H；播种发生在任何时间戳生成之前 | 自动测试 |
| S02-AC-11 | 订阅了不同事件类型的若干处理器，其中一个会抛错 | 发布一批事件后 `Pump` | 事件先在一次批量追加中落盘再分发；每个处理器按发布顺序收到自己订阅的事件；抛错的处理器不影响其他处理器；重复发布同一事件按 S01 的“重复”处理，只分发一次 | 自动测试 |
| S02-AC-12 | 主队列中有若干任务；后台任务一个正常完成、一个超过 `background_task_timeout_s`、一个被调用方取消 | `Pump` 并推进 `ManualClock` | 主队列任务只在 `Pump` 内按先后顺序执行，单次 `Pump` 不超过 `main_lane_budget_ms`（超出的留到下次）；超时任务被取消并报告超时；取消的任务报告取消；后台结果回到主队列处理；并发数不超过 `max_concurrent_background` | 自动测试 |
| S02-AC-13 | 一个测试用的有状态组件（计数器）订阅事件 | 运行若干事件，跨过 `snapshot_interval_s` 后再运行若干事件，然后停止并重启 | 间隔到达时写快照；停止时写最终快照；重启后“恢复快照 + 回放之后的事件”的状态与不重启时相同 | 自动测试 |
| S02-AC-14 | 子进程运行 `dev` 档运行时，持续发布事件并定时快照，每提交一批向父进程报告 | 父进程在随机时刻强杀，重复 20 次（次数是测试参数） | 每次重启都能启动；计数器状态等于存档中已提交事件数，且不少于已报告的提交数 | 自动测试（进程级） |
| S02-AC-15 | `dev` 档，无网络、无 Key、无设备 | 启动 → 发布测试事件 → 快照 → 停止 → 重启 | 全程成功；只构造了 Mock Provider；五个引擎占位模块都经历了启动与停止 | 自动测试 |
| S02-AC-16 | 某个模块 `Start` 抛错；或停止时某个后台任务不响应取消 | 启动；停止 | 启动失败，已启动模块逆序停止，存档关闭且可再次打开；停止在 `shutdown_timeout_ms` 后返回，最终快照已写入 | 自动测试 |
| S02-AC-17 | 本切片全部代码与配置 | 运行 `make verify` | 模块引用与 `module-dependencies.json` 一致；core 不出现 `UnityEngine`；Abstractions 无包引用；新增配置项通过 `make check-config` | `make verify` |
| S02-AC-18 | Quest 3，IL2CPP 构建 | 加载 `quest-lite` 档（LLM 改为 Mock）并启动 / 停止运行时 | YamlDotNet 解析无裁剪 / 反射错误，启动与停止成功 | DT，归 SP10，不在本切片验收 |

## 9. 待确认问题（已全部决定）

**2026-12-18 决定：** 用户同意 S02-Q1～Q13 全部按“推荐”一列执行（用户原话：“全部按推荐”），规格冻结。其中 Q2 批准引入 YamlDotNet（只用节点树），Q4 批准修改 `scripts/check_config.py`，Q12 批准新增键名与初稿值，Q13 批准 plan §2 的契约草案。下表保留原始候选，供追溯。

| # | 问题 | 候选 | 推荐 | 代价 / 需要确认 | 决定 |
|---|---|---|---|---|---|
| S02-Q1 | **范围**：`slices/README.md` 的 S02 内容是“配置加载与校验、配置档、密钥存储、模块组装、Mock 全链路”；S01 spec §2 已写明“事件总线、调度器、定时快照由 S02 负责”；SPEC §3.1 规定 M1 子集为进程内 Event Bus、单队列 Scheduler（含取消与超时）、日志 / 耗时 / Token 计量 | A. S02 包含配置、密钥、组装、Mock 全链路，**加上** M1 子集中的事件总线、单队列调度器、定时快照与恢复、日志与耗时计量；Token 计量归 S05<br>B. 只做 README 列出的五项，总线与调度另开切片 | **A**：没有总线和调度就跑不出“Mock 全链路”，S01 已把它们指给 S02 | 代价：S02 变大（约为 S01 的 1.2 倍）。确认：是否把 README 中 S02 的“内容”一栏补上“事件总线、调度器、快照定时” | 决定：按推荐（用户 2026-12-18） |
| S02-Q2 | **YAML 解析库**（Q-003，新增依赖，ADR-0002 已选定 YamlDotNet） | A. **YamlDotNet**（MIT），只用其表示模型（`YamlStream` 节点树），不用反射反序列化<br>B. 自写 YAML 子集解析器 | **A**：只用节点树 → 不需要反射，IL2CPP 裁剪风险最低；类型转换由我们按 schema 做 | 代价：新增一个包（版本取落地时最新稳定版并查漏洞，登记 THIRD_PARTY.md）；IL2CPP 可用性仍待 SP10（Q-003）。确认：批准引入 | 决定：按推荐（用户 2026-12-18） |
| S02-Q3 | **C# 端如何按 JSON Schema 校验**（`netstandard2.1`，不能引 GPL / AGPL；Newtonsoft.Json.Schema 是 AGPL 或商业许可，排除） | A. **自写校验器**，只支持 `schema/config/` 实际用到的关键字（`type`、`enum`、`const`、`minimum` / `maximum`、`required`、`additionalProperties`、`pattern`、`properties`、`items`）；测试中检查 schema 不得出现未支持的关键字<br>B. JsonSchema.Net（MIT），依赖 System.Text.Json，Unity 中冲突风险（ADR-0004 已因此不选 STJ）<br>C. NJsonSchema（MIT），较重，依赖反射 | **A**：无新依赖、IL2CPP 安全；与 Python 的一致性由 AC-01 / AC-05 和一组非法样例保证 | 代价：约 300 行代码 + 测试；以后 schema 想用新关键字要先给校验器加支持。确认：是否接受 | 决定：按推荐（用户 2026-12-18） |
| S02-Q4 | **YAML 1.1 布尔词**：PyYAML 把未加引号的 `off` / `on` / `yes` / `no` 读成布尔，YamlDotNet 节点树读成字符串，两边会不一致（ADR-0002 已踩过） | A. C# 加载器遇到这些未加引号的词直接报错，提示加引号或换词；同时给 `check_config.py` 加同样的检查（改 `scripts/`，需批准）<br>B. C# 端模仿 YAML 1.1 读成布尔<br>C. 只在 C# 端报错，Python 端不变 | **A**：两端结论一致，且从源头杜绝歧义 | 代价：要改 `scripts/check_config.py`（AGENTS.md §1.2）。确认：批准改脚本 | 决定：按推荐（用户 2026-12-18） |
| S02-Q5 | **第 4 层运行时设置与热更新** | A. S02 只实现第 1～3 层；配置在启动后不变，所有键都需重启生效；不加 `x-hot-reload`。第 4 层（持久化与界面）与热更新归第一个有设置界面的切片（建议 S12）<br>B. S02 实现第 4 层的内存 API（不持久化）<br>C. S02 实现第 4 层并存入 State Store | **A**：M1 没有设置界面，提前做的 API 没有调用方 | 代价：M1 中改配置要重启。确认：是否同意第 4 层归 S12 | 决定：按推荐（用户 2026-12-18） |
| S02-Q6 | **密钥存储实现的范围** | A. S02 实现 `ISecretStore` 接口、环境变量实现（开发 / CI）和 Mock；Android Keystore 实现放在 `unity/`，随 S05（Quest 上第一次真实调用 DeepSeek）做；DPAPI 归 M2 PC 运行时<br>B. S02 一并做 DPAPI（需新包 `System.Security.Cryptography.ProtectedData`，MIT）<br>C. S02 一并做 Android Keystore（需要 Unity 与头显） | **A**：S02 不需要头显；平台实现由宿主注入，接口不变 | 代价：S05 之前 Quest 上没有安全存储 Key 的方式（开发时只能用 Mock）。确认：Keystore 归 S05 是否可以 | 决定：按推荐（用户 2026-12-18） |
| S02-Q7 | **选中的 Provider 缺少密钥时**（用户可感知） | A. 启动失败，错误写明缺少的引用<br>B. 自动回退到 Mock 并记警告<br>C. 该 Provider 置为不可用，运行时照常启动，用到时再报错 | **A**：B 会让角色看似在工作、实际回复是假的，用户不知情；C 把错误推迟到对话时 | 代价：没有 Key 时整个运行时起不来；开发者需改用 `dev` 档。确认：是否同意 | 决定：按推荐（用户 2026-12-18） |
| S02-Q8 | **组装方式**（协调者可定） | A. 手写组装根（Runtime 中显式 `new`），按开关和 Provider 名选择<br>B. 引入 DI 容器（如 Microsoft.Extensions.DependencyInjection，MIT） | **A**：无反射、IL2CPP 安全，模块数少，手写更直观 | 代价：新增模块时要改组装根一处 | 决定：按推荐（用户 2026-12-18） |
| S02-Q9 | **线程模型** | A. 运行时自己不开主线程：宿主每帧调用 `Pump()`（Unity 的 `Update`，测试中手动调用），所有引擎状态的修改都在 `Pump` 内串行执行；后台任务在线程池运行，结果投递回主队列<br>B. 运行时自建专用线程，宿主通过消息与之交互 | **A**：确定性强、测试用 `ManualClock` 即可驱动、不与 Unity 主线程抢锁 | 代价：宿主必须持续调用 `Pump`；Quest 应用被挂起时运行时也停（与 SPEC §11.2 的预期一致）。确认：是否同意 | 决定：按推荐（用户 2026-12-18） |
| S02-Q10 | **总线落盘与恢复语义**（影响所有后续切片） | A. 发布的事件先进入待处理队列；每次 `Pump` 把一批事件**先批量追加到事件日志，再按顺序分发**；不提供“只分发不落盘”的事件。重启时每个有状态组件先恢复自己的快照，再由运行时把 `seq > 该快照 at_seq` 的事件按顺序交给它的 `Replay`（回放期间不得产生副作用、不得发布新事件）。运行时自身不发生命周期事件<br>B. 同 A，但允许发布不落盘的瞬时事件（高频数据用）<br>C. 先分发再落盘 | **A**：先落盘后分发保证强杀后不会出现“组件已响应但事件丢失”；瞬时事件等有实际需求（S07 高频观测）时再加 | 代价：每次 `Pump` 有一次 SQLite 事务（S01 基线：批 100 约 1～2 ms/批）；高频事件需要发布方自己节流。确认：是否同意，以及是否暂不提供瞬时事件 | 决定：按推荐（用户 2026-12-18） |
| S02-Q11 | **“Mock 全链路”的含义与引擎占位** | A. 五个引擎程序集各加一个空 `IModule`（只记录启动 / 停止），配合 Mock Provider 和测试用计数器组件跑通 AC-15；不新建宿主程序，测试项目即宿主<br>B. 不加占位，只用测试里的假模块<br>C. 另建控制台宿主程序（新模块，需 ADR） | **A**：开关与生命周期在真实程序集上验证，后续切片直接往占位里填 | 代价：五个程序集各多一个几乎为空的类。确认：是否同意 | 决定：按推荐（用户 2026-12-18） |
| S02-Q12 | **新增配置项与暂定值**（改 `config/defaults/` 与 `schema/` 须批准） | `runtime.secrets.store`：`platform`（`platform` / `env`），`dev` 档覆盖为 `env`<br>`runtime.event_bus.max_events_per_pump`：256<br>`runtime.scheduler.main_lane_budget_ms`：8<br>`runtime.shutdown_timeout_ms`：3000 | 按左列暂定，全部标“初稿”并入 Q-004；`main_lane_budget_ms` 按 Quest 72 Hz 一帧约 13.9 ms 留出渲染余量 | 确认：键名与暂定值；`dev` 档新增一行覆盖 | 决定：按推荐（用户 2026-12-18） |
| S02-Q13 | **Abstractions 新增契约**（AGENTS.md §1.2） | plan §2 列出的 `Config/`、`Secrets/`、`Runtime/` 三组接口与类型 | 按 plan §2 批准签名草案；实现中若需增减，像 S01 那样在状态卡“与 plan 草案的偏差”中列出，由协调者审核 | 确认：批准 plan §2 | 决定：按推荐（用户 2026-12-18） |
