# S01 事件与存储基础 — 方案（plan）

> 状态：已冻结 · 更新：2026-12-17 · 关联：S01、ADR-0001、SP10 · 规格：`./spec.md`

## 1. 方案概述

契约先行：先在 `SpatialLife.Abstractions` 落地时间、ID、HLC、事件信封和存储接口（不含任何实现和第三方依赖），同时在 `SpatialLife.Providers.Mock` 提供确定性 Mock（`ManualClock`、`DeterministicIdGenerator`、内存存储），使测试可以先写；然后在 `SpatialLife.Infrastructure` 实现真实版本：系统时钟、UUIDv7 生成器、HLC、JSON 序列化、SQLite 事件日志与快照、存档版本与迁移。

存储相关的测试写成**一套契约测试，分别对 Mock 与 SQLite 运行**，保证 Mock 的行为与真实实现一致（AGENTS.md 规则 5）。强杀恢复用一个独立的测试辅助进程验证。

与 ADR-0001 的关系：所有代码保持 `netstandard2.1` / C# 9，不引用 Unity；SQLite 与 JSON 库在 csproj 中用 NuGet 引用，在 Unity 侧用 asmdef 的 `precompiledReferences` 引用同名 DLL（放入 Unity 的方式在 SP10 确定）。本切片只在 dotnet 下验收，Quest IL2CPP 运行归 SP10。SQLite 绑定选定后，建议协调者补一份 ADR（ADR-0003，经用户同意）。

关键技术取舍（供审核）：

- **UUIDv7**：按 RFC 9562，前 48 位为 Unix 毫秒，`rand_a` 的 12 位用作同一毫秒内的单调计数器（起始值随机），溢出时借用下一毫秒；`rand_b` 62 位随机。时钟回拨时沿用上次的毫秒值。`Uuid7` 自己保存 16 字节大端表示，不直接用 `System.Guid` 的字节序，避免小端字段导致排序错误。
- **HLC**：标准算法（Kulkarni 等，2014）。`counter` 用 `int`，达到上限时推进 `wall_ms` 一毫秒。打开存档时用 `Seed(maxHlcInLog)` 设下限。
- **SQLite 用法**：WAL 模式；`synchronous` 取配置；每个批次一个事务；事件表 `id` 唯一索引；`BEFORE UPDATE / DELETE` 触发器拒绝改写；存档版本写在 `PRAGMA user_version`，节点 ID 与创建时间写在 `meta` 表。ID 列存 36 字符小写文本（字典序与时间序一致，便于调试），体积代价在 M1 可接受。
- **同步接口**（S01-Q8）：存储接口为同步方法，线程安全（内部单写者锁）；后台化由 S02 的调度器负责。

## 2. 契约先行

### 2.1 `SpatialLife.Abstractions`（先落地，签名为草案，类型名以术语表为准）

```csharp
// Time/
public interface IClock { long UtcNowMs { get; } }                 // Unix 毫秒

public readonly struct HlcTimestamp : IEquatable<HlcTimestamp>, IComparable<HlcTimestamp>
{ public long WallMs { get; } public int Counter { get; } }

public enum HlcObserveResult { Accepted, RejectedDrift }

public interface IHybridLogicalClock
{
    HlcTimestamp Now();                                            // 本地事件 / 发送
    HlcObserveResult Observe(HlcTimestamp remote);                 // 收到远端事件
    HlcTimestamp Last { get; }
    void Seed(HlcTimestamp floor);                                 // 打开存档后设下限
}

// Ids/
public readonly struct Uuid7 : IEquatable<Uuid7>, IComparable<Uuid7>
{
    public long UnixMs { get; }
    public override string ToString();                             // 36 字符小写
    public static bool TryParse(string text, out Uuid7 id);        // 只接受版本 7
}
public interface IIdGenerator { Uuid7 NewId(); }

// Events/
public enum EventSource { Observed, Realtime, Simulated, Inferred, User }
public enum StateDomain { RealWorld, Memory, VirtualAssets, Life, Tasks, System }

public sealed class EventEnvelope                                  // 不可变；字段与 schema 一一对应
{
    public Uuid7 Id { get; }            public string Type { get; }
    public int SchemaVersion { get; }   public HlcTimestamp Hlc { get; }
    public string Node { get; }         public EventSource Source { get; }
    public StateDomain Domain { get; }  public long? LeaseEpoch { get; }
    public string? BranchId { get; }    public string? CorrelationId { get; }
    public string PayloadJson { get; }  // 原始 JSON 对象文本，Abstractions 不依赖 JSON 库
}
public static class EnvelopeValidator                              // 与 schema 规则等价的校验
{ public static IReadOnlyList<string> Validate(EventEnvelope e); }
public interface IEventSerializer
{
    string Serialize(EventEnvelope envelope);                      // schema 字段名（snake_case）
    EventEnvelope Deserialize(string json);                        // 失败抛 EnvelopeFormatException
}

// Storage/
public interface IStorageFactory { IStorage Open(); }              // 选项由实现的构造参数提供
public interface IStorage : IDisposable
{ StorageInfo Info { get; } IEventLog Events { get; } ISnapshotStore Snapshots { get; } }
public sealed class StorageInfo { int SchemaVersion; Uuid7 NodeId; long CreatedAtMs; }

public interface IEventLog
{
    AppendResult Append(IReadOnlyList<EventEnvelope> batch);       // 原子；重复跳过；冲突整批拒绝
    IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount);
    StoredEvent? Find(Uuid7 id);
    long LastSeq { get; }
    HlcTimestamp? MaxHlc { get; }
}
public sealed class StoredEvent { long Seq; EventEnvelope Envelope; }
public enum AppendOutcome { Appended, Duplicate }
public sealed class AppendResult { IReadOnlyList<AppendOutcome> Outcomes; long LastSeq; }

public interface ISnapshotStore
{
    void Save(Snapshot snapshot);                                  // 原子；超出保留份数的旧快照同事务删除
    Snapshot? LoadLatest(string component, string? branchId = null);
}
public sealed class Snapshot
{ Uuid7 Id; string Component; int SchemaVersion; long AtSeq; HlcTimestamp Hlc;
  long? LeaseEpoch; string? BranchId; byte[] Payload; }

// 错误类型（均继承 StorageException 或 EnvelopeException）
EnvelopeFormatException, EnvelopeValidationException, EventIdConflictException,
StorageCorruptedException, StorageVersionTooNewException, StorageMigrationException, StorageBusyException
```

说明：`Snapshot` 允许被 `ISnapshotStore` 删除旧版本（保留策略），这不违反“只追加”——只追加约束的对象是事件日志。C# 9 在 `netstandard2.1` 下不使用 `record`（需要 `IsExternalInit` 垫片），统一用不可变类。

### 2.2 `SpatialLife.Providers.Mock`

`ManualClock`（可设置、可回拨）、`DeterministicIdGenerator`（固定种子，输出合法 UUIDv7）、`InMemoryStorageFactory`（事件日志与快照的内存实现，行为与 SQLite 版一致，强杀类用例除外）。

### 2.3 `SpatialLife.Infrastructure`

`SystemClock`、`Uuid7Generator(IClock)`、`HybridLogicalClock(IClock, long maxDriftMs)`、`JsonEventSerializer`（依赖 S01-Q2）、`SqliteStorageFactory(SqliteStorageOptions, IIdGenerator, IClock, IReadOnlyList<IStorageMigration>)`（依赖 S01-Q1）。`IStorageMigration { int FromVersion; void Apply(...) }` 放在 Infrastructure 内部，不进 Abstractions。

### 2.4 schema 与样例

`schema/events/event-envelope.schema.json` 不修改。新增 `schema/events/fixtures/envelope/valid/*.json` 与 `invalid/*.json`（每个非法样例只违反一条规则，文件名写明违反的规则）。

## 3. 模块改动

| 模块 / 目录 | 改动 | 执行角色 | 可并行 |
|---|---|---|---|
| `core/src/SpatialLife.Abstractions/` | §2.1 全部接口与类型（需批准：公共契约，AGENTS.md §1.2） | core-dev（T1 审核） | 否，最先 |
| `core/src/SpatialLife.Providers.Mock/` | §2.2 | core-dev | 与测试、配置并行 |
| `schema/events/fixtures/` | 信封样例 | core-dev | 与测试并行 |
| `scripts/`、`Makefile` | 样例的 schema 校验（S01-Q3 选 A 时；需批准） | 主 Agent | 是 |
| `config/defaults/runtime.yaml`、`schema/config/runtime.schema.json` | 新增配置项（S01-Q4；需批准） | 主 Agent | 是 |
| `core/tests/SpatialLife.Infrastructure.Tests/`（新） | AC 测试；存储契约测试对 Mock 与 SQLite 参数化 | test-author | 契约落地后 |
| `core/tests/SpatialLife.StorageKillHarness/`（新，控制台程序） | 强杀测试的子进程：持续追加 / 写快照并逐批报告 | test-author | 契约落地后 |
| `core/src/SpatialLife.Infrastructure/` | §2.3 实现；csproj 新增包引用、asmdef 新增预编译引用（依赖 S01-Q1、Q2 批准） | core-dev | 测试写完后 |
| `core/Directory.Packages.props`、`THIRD_PARTY.md` | 登记 SQLite 绑定与 JSON 库（批准后） | 主 Agent | 实现前 |
| `core/SpatialLife.Core.slnx` | 加入两个新测试项目 | core-dev | 是 |
| `docs/` | CHANGELOG、状态卡；交给 SP10 的运行说明 | doc-keeper | 最后 |

`module-dependencies.json` 不需要修改：只用到 Infrastructure → Abstractions、Mock → Abstractions。测试项目不受该文件约束，但不得被 `core/src` 引用。

## 4. 配置

全部写入 `config/defaults/runtime.yaml`，并在 `schema/config/runtime.schema.json` 中补充（加入 `required`、设置取值范围）。数值均为**初稿**，登记于 S01-Q4，SP10 实测后修订。

| 键 | 暂定值 | 范围 | 用途 |
|---|---|---|---|
| `runtime.storage.sqlite_synchronous` | `full` | `full` / `normal` | 提交的持久性级别 |
| `runtime.storage.busy_timeout_ms` | `5000` | ≥ 0 | 数据库被占用时的等待上限 |
| `runtime.storage.integrity_check_on_open` | `quick` | `disabled` / `quick` / `full` | 打开时的完整性检查（`quick_check` / `integrity_check`） |
| `runtime.storage.snapshots_kept` | `3` | ≥ 1 | 每个组件保留的快照份数 |
| `runtime.clock.hlc_max_drift_ms` | `60000` | ≥ 0 | 接受远端 HLC 的最大超前量 |

已有键 `database_file` 由 S01 使用；`snapshot_interval_s`（由 S02 的调度器使用）与 `backups_kept`（S01-Q6）本切片不读取。测试中的强杀次数（20）、批次大小等是测试参数，不进运行时配置。

## 5. 测试策略

- **框架**：沿用 xunit。新测试项目 `SpatialLife.Infrastructure.Tests` 引用 Abstractions、Infrastructure、Providers.Mock。
- **契约测试**：`EventLogContract`、`SnapshotStoreContract` 为抽象测试类，`InMemory*Tests` 与 `Sqlite*Tests` 各继承一次（AC-08～AC-10、AC-12）。SQLite 测试每个用例用临时目录中的独立文件。
- **ID / HLC**（AC-01～AC-05）：纯单元测试，`ManualClock` 驱动回拨、停滞。
- **schema 一致性**（AC-06、AC-07）：C# 测试遍历 `schema/events/fixtures/envelope/`，按目录判定期望结果；另由 S01-Q3 选定的方式用 schema 校验同一批样例。AC-07 还会把 C# 构造的信封序列化到临时目录，再交给 schema 校验（Q3 选 A 时，由测试输出到 `core/artifacts/` 下，Python 检查一并校验；选 B 时在测试内完成）。
- **强杀**（AC-13、AC-14）：测试启动 `StorageKillHarness` 子进程，读取其 stdout 中“已提交 seq”行，随机等待 50～500 ms 后 `Process.Kill`，循环 20 次；每次重开后执行 `PRAGMA integrity_check`。这验证的是进程被杀，不验证掉电。
- **版本与损坏**（AC-15、AC-16）：用测试专用迁移（1→2）和人为写坏的文件；比较文件 SHA-256 确认未改动。
- **边界**（AC-17）：已有 `SpatialLife.ArchitectureTests` 与 `make check-config`。
- **性能基线（不作为 AC）**：在开发机上记录 1 万条事件分批写入与顺序读取的耗时，写进 tasks 状态卡，作为 SP10 在 Quest 上对比的基线。
- **DT**：本切片无。Quest 上的写入、查询与强杀 20 次由 SP10 执行，S01 交付 `StorageKillHarness` 的逻辑与运行说明供其复用。

## 6. 风险与回退

| 风险 | 降级或回退 |
|---|---|
| 选定的 SQLite 绑定在 Quest IL2CPP 上加载原生库失败（SP10 发现） | 换 S01-Q1 的备选 B（同一原生库，只换封装层）；或改用 Unity 侧打包好的原生库，只替换 Infrastructure 中的 SQLite 封装，接口不变 |
| JSON 库在 IL2CPP 下因反射被裁剪 | 只对信封使用手写读写（不依赖反射）；payload 保持原始文本；必要时加 `link.xml`（Unity 侧，SP10 处理） |
| asmdef 的 `precompiledReferences` 与 csproj 的 NuGet 引用不一致，被 ArchitectureTests 误报或漏检 | 在 ArchitectureTests 中只校验模块间引用；第三方 DLL 的一致性由 SP10 的 Unity 构建验证 |
| 强杀测试在 CI 上不稳定（计时相关） | 用“已报告提交数”做下限判定，不依赖具体时机；失败时输出子进程日志与数据库副本便于复现 |
| `Uuid7` 与 `System.Guid` 互转时字节序出错 | 不在存储中使用 `Guid`；AC-01、AC-02 覆盖字符串与比较顺序 |
| 规格 §13 之后的专项设计改变事件日志结构 | 通过存档 schema 版本与迁移机制升级，不改已发布的版本 |
