# 术语表

> 状态：生效 · 更新：2026-12-17 · 关联：全部 · SPEC 全文

命名以本表为准。新增术语时按类别插入，代码标识符一栏是对应的英文名。

| 术语 | 代码标识符 | 定义 |
|---|---|---|
| 角色 / Agent | `Agent` | 拥有统一 Agent ID 的数字生命个体，跨设备只有一个身份 |
| 节点 | `Node` | 运行 SpatialLife 的设备：Quest 或 PC |
| 房间 | `Room` | 有稳定 Room ID、坐标参考和地图版本的真实空间 |
| 真实世界状态 | `RealWorldState` | 只能由观测、经验证的更新或用户校正改变（SPEC §5.1） |
| 虚拟世界状态 | `VirtualWorldState` | 角色和虚拟资产的状态，可以按授权修改 |
| 观测 | `Observation` | 一次带时间、位姿、来源设备的传感器证据 |
| 真实物体 | `RealObject` | 物体中心地图里的一个实例，带有类别、位置、置信度 |
| 虚拟资产 | `VirtualAsset` | 角色或用户摆放的虚拟物品 |
| 世界锚定 / 物体锚定 | `WorldAnchor` / `ObjectAnchor` | 虚拟资产相对房间坐标定位，或相对支撑物体定位（SPEC §5.2） |
| 事件信封 | `EventEnvelope` | 每个事件和记录都带有的 ID、HLC、来源、状态域等字段 |
| 来源 | `Source` | `observed`、`realtime`、`simulated`、`inferred`、`user` 五类 |
| 状态域 | `StateDomain` | 决定写入权的数据分区（SPEC §11.1） |
| 租约 | `Lease` | 生命状态的单主写入权，带代次（epoch） |
| 分支 | `Branch` | 网络分区期间某个节点单独推进的生命状态 |
| 工作记忆 / 情景记忆 / 语义记忆 / 空间记忆 | `WorkingMemory` / `EpisodicMemory` / `SemanticMemory` / `SpatialMemory` | 四层记忆（规格 §7.4） |
| MCP Server | `McpServer` | 以 MCP 协议对外提供空间工具（FR-16） |
| 手-物交互事件 | `HandObjectEvent` | 由手部轨迹与物体状态变化推断的拿起、放下、移动事件 |
| 离线补偿 | `OfflineCompensation` | 恢复运行时，用离散事件补算离线期间的生活 |
| 语义动作 | `SemanticAction` | 认知层下发给角色执行层的动作，如 `move_to`、`look_at` |
| Provider | `Provider` | 外部能力的可替换实现：模型、ASR、TTS、视觉等 |
| 配置档 | `Profile` | 一组配置覆盖：`quest-lite`、`pc-full`、`dev` |
| 角色包 | `Pack` | 模型、人格、语音配置的组合（SPEC §8.1） |
| 协调者 | Coordinator | 当前负责派任务、验收、提交的会话，同一时间只有一个，可以属于任何 harness |
| harness | Harness | 运行 Agent 的工具，如 claude-code、codex、cursor |
| 能力档 | Tier | T1、T2、T3，角色按能力档选模型，各 harness 自行对照具体模型 |
| 执行记录 | Execution record | 每个改动一行，写明执行者的 harness 和模型（agent-collaboration.md §6） |
| 协调通道 | Coordination channel | `.coord/` 下的 md 文件，跨 harness 通信用，由 `scripts/coord.py` 操作 |
| 切片 | Slice | 一个可交付需求的单位，编号 `SNN` |
| 验证项 | Spike | 回答一个技术问题的最小实验，编号 `SPNN` |
| 设备验证 | Device test | 需要用户在真机上执行的步骤，编号 `DT-NNN` |
