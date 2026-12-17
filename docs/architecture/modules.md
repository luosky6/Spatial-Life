# 模块与依赖方向

> 状态：生效 · 更新：2026-12-17 · 关联：D-11、D-14、ADR-0001 · SPEC §3、§3.2

## 1. 分层

```mermaid
flowchart TB
  subgraph unity["unity/（表现层与设备层，C# + Unity）"]
    UQ[Platform.Quest<br/>PCA、MRUK、锚点、音频]
    UP[Platform.Pc<br/>数字房间]
    UA[Presentation<br/>角色、VRM、UI]
  end
  subgraph core["core/src（纯 C#，netstandard2.1）"]
    RT[Runtime<br/>组装根]
    SP[Spatial] & WO[World] & LI[Life] & CO[Cognition] & AV[Avatar]
    IN[Infrastructure<br/>事件总线、调度、存储、配置]
    PR[Providers.DeepSeek / Providers.Mock]
    AB[Abstractions<br/>契约]
  end
  BR[bridge-dsh/（TS，M4）] -. WebSocket + schema .-> RT
  SC[sidecar/（Python，M2+）] -. WebSocket + schema .-> RT
  unity --> RT
  RT --> SP & WO & LI & CO & AV & IN & PR
  SP & WO & LI & CO & AV & IN & PR --> AB
```

## 2. 依赖规则

允许的引用以 [`core/module-dependencies.json`](../../core/module-dependencies.json) 为唯一来源。`SpatialLife.ArchitectureTests` 会检查三件事：csproj 引用、asmdef 引用都与该文件一致，并且 core 代码中不出现 `UnityEngine`。

1. **`Abstractions` 不依赖任何模块。** 它只包含接口、值类型、事件信封和错误类型，不放实现。
2. **五个引擎（Spatial、World、Life、Cognition、Avatar）互不引用。** 它们之间只通过两种方式协作：
   - 事件总线上的事件（类型定义在 Abstractions，信封见 [event-envelope.schema.json](../../schema/events/event-envelope.schema.json)）；
   - Abstractions 中定义的查询接口（如 `ISpatialQuery`），由某个引擎实现，并由 Runtime 注入给其他引擎。
3. **Provider 只实现 Abstractions 中的接口。** 每个接口都有 `Providers.Mock` 实现，`dev` 配置档默认全部使用 Mock。
4. **只有 `Runtime` 可以引用所有模块。** 它根据配置决定构造哪些模块、选用哪个 Provider。
5. **`unity/` 只引用 `Runtime` 和 `Abstractions`**，通过实现设备接口（`ISensorProvider`、`ISpatialTracker`、`IAvatarRenderer` 等）把设备能力注入给 core。
6. **跨进程的边界一律走 `schema/`。** TS 和 Python 的类型都从 schema 生成，不手写。

## 3. 模块职责

| 程序集 | 职责 | 对应规格 |
|---|---|---|
| `SpatialLife.Abstractions` | ID、`IClock`、HLC、事件信封、来源和状态域枚举、Provider 与设备接口、配置和密钥访问接口 | §9.1、§13 |
| `SpatialLife.Infrastructure` | 事件总线、调度器、SQLite 存储与事件日志、快照、配置加载与校验、可观测性 | §3.1、§12、§13 |
| `SpatialLife.Spatial` | 真实世界状态：观测、物体中心地图、身份关联、空间记忆、房间生命周期 | §4 |
| `SpatialLife.World` | 虚拟世界状态：虚拟资产、世界锚定与物体锚定、锁定、冲突检测 | §5 |
| `SpatialLife.Life` | 活动、需求、行为选择、离线补偿 | §6 |
| `SpatialLife.Cognition` | 唤醒策略、上下文构建、记忆检索、工具注册与授权、Agent Loop | §7 |
| `SpatialLife.Avatar` | 语义动作契约，以及执行状态（完成、失败、取消、超时） | §8 |
| `SpatialLife.Providers.DeepSeek` | DeepSeek 文本和视觉调用 | §7.2 |
| `SpatialLife.Providers.Mock` | 所有接口的确定性 Mock | AGENTS.md 规则 5 |
| `SpatialLife.Runtime` | 组装、配置档、租约与所有权（M3 起） | §11 |

新增模块需要提交 ADR，并更新 `module-dependencies.json`、本表、`core/SpatialLife.Core.slnx`，以及对应的 csproj 和 asmdef。

## 4. 仓库顶层目录

| 目录 | 内容 | 主要负责角色 |
|---|---|---|
| `core/` | 纯 C# 核心与测试 | core-dev、test-author |
| `unity/` | Unity 工程（Quest 与 PC 共用；在 SP00 中创建） | unity-dev |
| `schema/` | JSON Schema：配置、事件、内容包、工具（跨语言契约） | core-dev（需批准） |
| `config/` | 分层配置：defaults、profiles、local | 主 Agent |
| `content/` | 随仓库发布的内容：默认角色包，以及后续的预制资产目录 | 主 Agent |
| `bridge-dsh/` | DSH 插件（M4） | integration-dev |
| `sidecar/` | PC 端可选 Python 服务（M2+） | integration-dev |
| `tools/` | 录制回放、分析工具 | integration-dev、spike-analyst |
| `scripts/` | 仓库检查脚本 | 主 Agent |
| `docs/` | 文档 | 见 [documentation.md](../conventions/documentation.md) |
