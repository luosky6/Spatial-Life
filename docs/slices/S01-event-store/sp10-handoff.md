# S01 交给 SP10：在 Unity / Quest 上运行存储

> 状态：生效 · 更新：2026-12-18 · 关联：S01、SP10、Q-005、Q-004 · 规格：`./spec.md` · 方案：`./plan.md`

S01 只在 dotnet 下验收。本文写给 SP10：怎样把 `core/src` 接进 Unity，在 Quest 3（IL2CPP / Android arm64）上跑写入、查询和强杀测试，以及哪些事情 S01 没做、要 SP10 决定。

## 1. S01 交付了什么

| 产物 | 位置 | 说明 |
|---|---|---|
| 契约 | `core/src/SpatialLife.Abstractions/{Time,Ids,Events,Storage}/` | 不引用任何包 |
| 实现 | `core/src/SpatialLife.Infrastructure/{Time,Ids,Events,Storage}/` | `SystemClock`、`Uuid7Generator`、`HybridLogicalClock`、`JsonEventSerializer`、`SqliteStorageFactory` |
| Mock | `core/src/SpatialLife.Providers.Mock/` | `ManualClock`、`DeterministicIdGenerator`、`InMemoryStorageFactory` |
| 工作负载 | `core/tests/SpatialLife.StorageKillHarness/Workloads.cs` | 追加循环、快照循环、恢复校验、基准；只用 Abstractions 类型，可直接拷进 Unity 脚本 |
| 子进程入口 | `core/tests/SpatialLife.StorageKillHarness/Program.cs` | dotnet 下的 `append` / `snapshot` / `bench` 命令；Unity 里不用 |
| 开发机基线 | `./tasks.md` 状态卡 | Quest 结果与它对比 |

## 2. 把 core 接进 Unity

1. Unity 工程用本地包引用 `core/src`（`package.json` 名为 `com.spatiallife.core`），例如在 `unity/Packages/manifest.json` 写 `"com.spatiallife.core": "file:../../core/src"`。目前 manifest 里还没有这一项，加不加、何时加由 SP10 决定。
2. 托管 DLL。`SpatialLife.Infrastructure.asmdef` 设了 `overrideReferences: true`，`precompiledReferences` 列出了：
   - `Newtonsoft.Json.dll`：建议装 Unity 官方包 `com.unity.nuget.newtonsoft-json`（13.0.x，IL2CPP 可用），不要再拷一份 NuGet 的 DLL，避免重复；
   - `SQLitePCLRaw.core.dll`、`SQLitePCLRaw.provider.e_sqlite3.dll`：从 NuGet 包 2.1.14 的 `lib/netstandard2.0/` 取，放进 Unity 工程的 `Assets/Plugins/`（或单独的本地包）。
   这几个 DLL 不到位时，Unity 编译 `SpatialLife.Infrastructure` 会报缺引用，这是预期的。
3. 原生库。`SQLitePCLRaw.lib.e_sqlite3` 2.1.14 的 `runtimes/android-arm64/native/libe_sqlite3.so` 放进 `Assets/Plugins/Android/arm64-v8a/`（Import Settings：Android、ARM64）。Editor 下还需要宿主平台的原生库（例如 `runtimes/win-x64/native/e_sqlite3.dll`）。provider 用 `DllImport("e_sqlite3")`，名字要对上。
4. IL2CPP 裁剪：S01 没有用反射序列化（Newtonsoft 只用 reader / writer 和 `JObject`）。如果真机上出现类型被裁剪，在 `unity/` 的 `link.xml` 中保留 `SQLitePCLRaw.*` 和 `Newtonsoft.Json`，并写明原因（coding.md §2）。
5. 存档路径用 `Application.persistentDataPath` 拼 `runtime.storage.database_file`；不要放在 `StreamingAssets`。

## 3. 在 Quest 上要跑的三项

在一个只用于验证的 MonoBehaviour 里组装（示意，C# 9）：

```csharp
var clock = new SystemClock();
var ids = new Uuid7Generator(clock);
var hlc = new HybridLogicalClock(clock, 60000);
// 取值与 config/defaults/runtime.yaml 的 runtime.storage 一致；构造参数没有默认值，必须全部传入
var options = new SqliteStorageOptions(Path.Combine(Application.persistentDataPath, "sp10.db"),
    SqliteSynchronous.Full, 5000, IntegrityCheckMode.Quick, 3);
using (var storage = new SqliteStorageFactory(options, ids, clock).Open())
{
    if (storage.Events.MaxHlc.HasValue) hlc.Seed(storage.Events.MaxHlc.Value);
    // 在后台线程调用，不要放在 Update() 里
}
```

| 项 | 做法（`Workloads` 里的方法） | 记录 |
|---|---|---|
| 写入 / 查询 | `Workloads.Benchmark(storage, ids, hlc, 10000, 100)` 与批 1000 各跑 3 次，`full` / `normal` 各一遍 | `BENCH` 行原样记下，与开发机基线对比 |
| 追加强杀 20 次 | 后台线程跑 `Workloads.AppendLoop(...)`，把 `COMMITTED <seq>` 写到 logcat；在随机时刻用 `adb shell am force-stop <包名>`（或 `kill -9 <pid>`）杀进程；重启后打开存档 | 每次：`Open()` 不抛异常（默认 `quick_check` 通过）；`LastSeq` 是批大小的倍数，且不小于杀前最后一条 `COMMITTED` |
| 快照强杀 20 次 | 同上，跑 `Workloads.SnapshotLoop(..., batchSize: 5, snapshotBytes: 2 MiB, ...)`，日志为 `SNAPSHOT <atSeq> <value>` | 每次：`Workloads.Recover(storage, out var latest)` 不抛异常且等于 `Workloads.Replay(storage.Events, 0, 0)`；`latest.AtSeq` 不小于杀前最后一条 `SNAPSHOT` 的 at_seq |

dotnet 下的同一套判定见 `core/tests/SpatialLife.Infrastructure.Tests/KillTests.cs`（AC-13、AC-14），可以对照着写。强杀次数是参数，dotnet 下可用环境变量 `S01_KILL_ITERATIONS` 改。

## 4. 留给 SP10 决定 / 验证

- Q-005：SQLitePCLRaw 与 Newtonsoft.Json 在 Quest IL2CPP 上能否加载、能否通过上面三项；失败时按 S01 plan §6 的退路处理（换 Microsoft.Data.Sqlite 封装或 Unity 侧打包的原生库，只改 `Infrastructure/Storage/SqliteNative.cs` 一层）。
- Q-004：`runtime.storage.sqlite_synchronous`、`busy_timeout_ms`、`integrity_check_on_open`、`snapshots_kept`、`runtime.clock.hlc_max_drift_ms` 都是初稿值，按真机结果修订。打开时的 `quick_check` 耗时随库大小增长，需要在 Quest 上量一下。
- 掉电不在 S01 验证范围内；强杀只验证进程被杀。
- 真机结论必须写实验记录（AGENTS.md 规则 13），不要用 Editor 结果代替。
