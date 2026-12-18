# S02 运行时与配置 — 方案（plan）

> 状态：已冻结 · 更新：2026-12-18 · 关联：S02、ADR-0002、ADR-0004 · 规格：`./spec.md`

## 1. 方案概述

契约先行：先在 Abstractions 落地配置视图、密钥、运行时三组接口（§2，2026-12-18 已批准，S02-Q13），测试与实现随后并行。

- **配置**（Infrastructure）：`IConfigSource` 给出各层的 YAML 文本 → YamlDotNet 节点树（不用反射，S02-Q2）→ 按 configuration.md §2 合并（覆盖层不得新增键）→ 自写的 JSON Schema 子集校验器（S02-Q3）逐 section 校验并汇总全部错误 → 得到不可变的配置树，以 `IConfigSection` 只读视图交给各模块。schema 与 defaults 的 JSON / YAML 文本也由 `IConfigSource` 提供，dotnet 中从仓库目录读取，Unity 中由宿主提供（打包方式在 SP10 确定）。
- **密钥**（Infrastructure + Mock）：`SecretRef` 解析 `secret://group/name`；`EnvironmentSecretStore` 映射到 `SPATIALLIFE_SECRET_<GROUP>_<NAME>`；平台实现由宿主注入（S02-Q6）。只解析被选中的 Provider 引用的密钥（S02-Q7）。
- **总线与调度**（Infrastructure）：单线程 `Pump` 模型（S02-Q9）。`Pump` 依次：收取后台结果 → 取最多 `max_events_per_pump` 个待处理事件，一次 `IEventLog.Append` 落盘 → 按发布顺序分发（重复事件不再分发）→ 在 `main_lane_budget_ms` 内执行主队列任务 → 检查快照定时。后台任务走线程池，带 `CancellationToken` 与超时（S02-Q10）。
- **组装**（Runtime，S02-Q8）：手写组装根 `RuntimeHost`，启动顺序固定：加载配置 → 校验 → 解析密钥 → `IStorageFactory.Open()` → `IHybridLogicalClock.Seed(storage.MaxHlc)`（S01 交给 S02 的义务）→ 构造 Provider 与开启的模块 → 有状态组件恢复快照并回放 → 按顺序 `Start` → 进入 `Pump`。停止时逆序：停止接收 → 排空待处理事件 → 取消后台任务（最多等 `shutdown_timeout_ms`）→ 最终快照 → 逆序 `Stop` → 关闭存档。
- 与 ADR 的关系：ADR-0002（YAML + JSON Schema，YamlDotNet）不变，S02 是其运行时落地；ADR-0004 的 Newtonsoft.Json 用于读取 schema 文件。S02-Q3 已定为自写子集校验器，建议协调者补一条 ADR（C# 端 schema 校验采用自写子集）。

## 2. 契约先行（已批准，S02-Q13）

签名为草案；命名空间与 S01 一致（`SpatialLife.Abstractions.*`）。实现中如需增减，在 tasks.md 状态卡“与 plan 草案的偏差”中列出，由协调者审核。

### 2.1 `Abstractions/Config/`

```csharp
public interface IConfigSection                   // 不可变；路径用点分隔，如 "storage.busy_timeout_ms"
{
    string Path { get; }                          // 本节在整棵树中的路径，如 "runtime"
    bool Has(string key);
    IConfigSection Section(string key);           // 不存在时抛 ConfigException
    string GetString(string key);
    long GetInt(string key);
    double GetNumber(string key);
    bool GetBool(string key);
    IReadOnlyList<string> GetStringList(string key);
    IReadOnlyList<string> Keys { get; }
}

public interface IConfigSource                    // 宿主提供：dotnet 读仓库目录，Unity 读打包资源
{
    IReadOnlyList<ConfigDocument> Defaults();     // config/defaults/*.yaml
    ConfigDocument? Profile(string name);         // config/profiles/<name>.yaml
    ConfigDocument? Local();                      // 本机覆盖，可无
    string? Schema(string section);               // schema/config/<section>.schema.json 文本
}

public sealed class ConfigDocument { public string Name { get; } public string Text { get; } }

public sealed class ConfigError { public string File { get; } public string KeyPath { get; } public string Message { get; } }
public sealed class ConfigException : Exception { public IReadOnlyList<ConfigError> Errors { get; } }
```

### 2.2 `Abstractions/Secrets/`

```csharp
public readonly struct SecretRef                  // secret://<group>/<name>，与 schema 的 pattern 相同
{
    public string Group { get; }
    public string Name { get; }
    public static bool TryParse(string text, out SecretRef value);
    public override string ToString();            // 只输出引用本身
}

public interface ISecretStore
{
    bool TryResolve(SecretRef reference, out string value);
}

public sealed class SecretUnavailableException : Exception   // 消息只含引用，不含值
{
    public SecretRef Reference { get; }
}
```

### 2.3 `Abstractions/Runtime/`

```csharp
public interface IEventBus
{
    void Publish(EventEnvelope envelope);                         // 入队；在下一次 Pump 中落盘后分发
    IDisposable Subscribe(string typePrefix, Action<StoredEvent> handler);
}

public interface IScheduler
{
    void Enqueue(Action work);                                    // 主队列，只在 Pump 内执行
    void RunBackground(Func<CancellationToken, object?> work,
                       Action<BackgroundResult> onComplete,       // 在主队列中回调
                       CancellationToken cancel = default);       // 超时取 runtime.scheduler.background_task_timeout_s
}

public sealed class BackgroundResult { public BackgroundStatus Status { get; } public object? Value { get; } public Exception? Error { get; } }
public enum BackgroundStatus { Completed, Failed, TimedOut, Cancelled }

public interface IModule
{
    string Name { get; }                                          // 与 runtime.modules 的键一致
    void Start(IModuleContext context);
    void Stop();
}

public interface IModuleContext
{
    IConfigSection Config { get; }        // 本模块的 section（如 "spatial"），不含 providers 中的密钥值
    IEventBus Bus { get; }
    IScheduler Scheduler { get; }
    IClock Clock { get; }
    IHybridLogicalClock Hlc { get; }
    IIdGenerator Ids { get; }
    ILog Log { get; }
    void RegisterStateful(IStatefulComponent component);          // 只能在 Start 之前（构造阶段）注册
}

public interface IStatefulComponent
{
    string ComponentId { get; }                                   // 快照的 component 键
    int SnapshotSchemaVersion { get; }
    byte[] Capture();
    void Restore(Snapshot? snapshot);                             // null = 无快照，从初始状态开始
    void Replay(StoredEvent stored);                              // 回放期间不得有副作用、不得发布事件
}

public enum LogLevel { Trace, Debug, Info, Warn, Error }
public interface ILog
{
    bool IsEnabled(LogLevel level);
    void Write(LogLevel level, string category, string message, Exception? error = null);
}
```

`RuntimeHost` 本身（构造参数：`IConfigSource`、profile 名、数据目录、可选的平台 `ISecretStore`、`ILog` 输出端）放在 `SpatialLife.Runtime`，不进 Abstractions；Unity 只引用 Runtime 与 Abstractions（modules.md §2 规则 5），无需改 `module-dependencies.json`。

### 2.4 schema 与配置的变化（已批准，S02-Q12）

`schema/config/runtime.schema.json` 新增（均为 required，`additionalProperties: false` 不变）：

| 键 | 类型与约束 | 默认值（初稿） |
|---|---|---|
| `runtime.secrets.store` | enum `platform` / `env` | `platform`（`dev` 档覆盖为 `env`） |
| `runtime.event_bus.max_events_per_pump` | integer 1～10000 | 256 |
| `runtime.scheduler.main_lane_budget_ms` | integer 1～100 | 8 |
| `runtime.shutdown_timeout_ms` | integer 100～60000 | 3000 |

不新增 `x-hot-reload`（S02-Q5）。不改事件 schema、存档格式与 S01 的存档版本。

### 2.5 新依赖（已批准，S02-Q2）

| 包 | 许可证 | 用途 | 引用方 | 随包分发 |
|---|---|---|---|---|
| YamlDotNet（落地时最新稳定版，先查已知漏洞） | MIT | 解析 YAML 为节点树 | `SpatialLife.Infrastructure`（csproj + asmdef `precompiledReferences`） | 是 |

## 3. 模块改动

| 模块 / 目录 | 改动 | 执行角色 | 可并行 |
|---|---|---|---|
| `core/src/SpatialLife.Abstractions/{Config,Secrets,Runtime}/` | §2 契约 | core-dev（T1） | 否，最先做 |
| `config/defaults/runtime.yaml`、`config/profiles/dev.yaml`、`schema/config/runtime.schema.json` | §2.4 | 主 Agent | 与契约并行 |
| `core/Directory.Packages.props`、`THIRD_PARTY.md`、Infrastructure csproj / asmdef | §2.5 | 主 Agent | 与契约并行 |
| `scripts/check_config.py` | 未加引号的 YAML 1.1 布尔词报错（S02-Q4，已批准） | 主 Agent | 与契约并行 |
| `core/tests/SpatialLife.Runtime.Tests/`（新）、`core/tests/SpatialLife.RuntimeKillHarness/`（新，或扩展 S01 的 StorageKillHarness） | AC 测试（预期红） | test-author | 契约后，与 A～C 并行 |
| A. `core/src/SpatialLife.Infrastructure/Config/` | `YamlConfigReader`、`ConfigMerger`、`SchemaValidator`（子集）、`ConfigTree`、`FileSystemConfigSource` | core-dev（T2） | 是 |
| B. `core/src/SpatialLife.Infrastructure/Secrets/`、`core/src/SpatialLife.Providers.Mock/`（密钥部分） | `EnvironmentSecretStore`、`SecretRedactor`；`InMemorySecretStore` | core-dev（T2），需 Opus 审查 | 是 |
| C. `core/src/SpatialLife.Infrastructure/{Runtime,Observability}/`、`core/src/SpatialLife.Providers.Mock/`（其余） | `EventBus`、`Scheduler`、`SnapshotTimer`、`Log` 与输出端；`InMemoryConfigSource`、`RecordingLog` | core-dev（T2） | 是 |
| D. `core/src/SpatialLife.Runtime/`、五个引擎程序集 | `RuntimeHost`、`RuntimeOptions` / `ProvidersOptions` 手写绑定、引擎占位 `IModule` | core-dev（T1：启动 / 恢复顺序是高风险部分） | 否，A～C 之后 |
| `docs/architecture/configuration.md`、`docs/slices/S01-event-store/sp10-handoff.md`（追加 S02 部分）、CHANGELOG | 文档同步 | 主 Agent / doc-keeper | 最后 |

A、B、C 改的目录互不重叠（Mock 程序集中按文件分开：B 只加 `InMemorySecretStore.cs`），可由三个会话并行；测试项目由 test-author 单独负责。

## 4. 配置

- 新增键见 §2.4，全部标“初稿”，并入 Q-004。
- 已有键开始被读取：`runtime.modules.*`、`runtime.storage.{database_file,snapshot_interval_s,…}`、`runtime.scheduler.{background_task_timeout_s,max_concurrent_background}`、`runtime.observability.log_level`、`privacy.log_redaction`、`providers.*.default`。`record_token_usage`、`record_latency`：S02 只记录任务耗时，Token 计量归 S05。
- 配置档选择不进配置文件：由宿主传入（Unity 由构建设置，测试显式传入）。

## 5. 测试策略

- AC-01～AC-16 全部为自动测试，时间由 `ManualClock` 驱动；后台任务的超时用可注入的计时源，避免依赖真实等待。
- AC-01 用仓库真实配置；AC-02～AC-05 用测试项目内的覆盖样例。按 S02-Q4，同一组非法样例也交给 `check_config.py` 跑一遍（脚本加一个 `--fixtures` 参数，属于 Q4 已批准的脚本改动），两端结论一致。
- AC-08 扫描日志、存档文件字节和异常消息中的特征串。
- AC-14 进程级强杀沿用 S01 的做法（子进程报告提交数，`DOTNET_HOST_PATH` 启动）。
- AC-17 由 `make verify` 覆盖。
- AC-18 是 DT，归 SP10：在 sp10-handoff.md 中追加“加载 quest-lite（LLM 改 Mock）并启动 / 停止”的步骤与判定。

## 6. 风险与回退

| 风险 | 降级或回退 |
|---|---|
| YamlDotNet 在 IL2CPP 下被裁剪或出错（Q-003） | 只用节点树已最大限度避开反射；仍失败时加 `link.xml`，或退到自写 YAML 子集解析（配置文件只用映射、序列、标量） |
| 自写 schema 校验器与 Python 结论不一致 | 共享非法样例双端跑；校验器遇到未支持的关键字直接报错而不是忽略 |
| 每次 `Pump` 一个 SQLite 事务在 Quest 上过慢 | `max_events_per_pump` 与调用频率可调；必要时改为每 N 帧落盘一次（需重新评估强杀语义，回到用户确认） |
| 线程池后台任务回调越界修改状态 | 结果只经主队列投递；测试中断言回调线程就是 `Pump` 线程 |
| 宿主忘记 Seed HLC 或顺序出错 | 由 `RuntimeHost` 统一负责，宿主拿不到未播种的时钟；AC-10 覆盖 |
