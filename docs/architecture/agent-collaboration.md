# 多 Agent 协作规范

> 状态：生效 · 更新：2026-12-17 · 关联：全部切片与验证项 · SPEC §20 · 角色定义见 `.claude/agents/`，守则见 [AGENTS.md](../../AGENTS.md)

本规范回答四个问题：谁做什么（§1、§2）、彼此如何通信（§3）、一件事按什么流程走完（§4、§5）、如何跨会话接续而不丢信息（§6、§7）。

设计原则：

- **上下文隔离**：每个 Agent 只读自己任务需要的文件。
- **职责分离**：写代码的不给自己验收，写测试的不看实现。
- **文件是唯一的事实来源**：消息只做短协调，结论一律写进仓库文件。
- **真机是人的工作**：Agent 不能戴头显，凡需真机的步骤都走“设备验证队列”（§3.5）。

## 1. 角色

| 角色 | 定义文件 | 默认模型 | 能写 | 职责 |
|---|---|---|---|---|
| 主 Agent（协调者） | 会话本身 | Opus | 全部 | 和用户确认需求与决策；拆任务、派任务、合并结果；按 DoD 验收；提交 |
| 切片规划 `slice-planner` | `slice-planner.md` | Opus | `docs/slices/` | 起草 spec、plan、tasks；规格里的空白列为“待确认”，不自己定 |
| 核心开发 `core-dev` | `core-dev.md` | Sonnet | `core/src/`、`schema/`（经批准时） | 在模块边界内实现纯 C# 逻辑 |
| Unity 开发 `unity-dev` | `unity-dev.md` | Sonnet | `unity/` | 表现层、设备适配层、Provider 的 Unity 侧实现；生成设备验证单 |
| 集成开发 `integration-dev` | `integration-dev.md` | Sonnet | `bridge-dsh/`、`sidecar/`、`tools/` | DSH 插件、Python sidecar、录制回放与分析工具 |
| 测试编写 `test-author` | `test-author.md` | Sonnet | `core/tests/`、各子项目的测试目录 | 依据 AC 和契约先写测试（预期失败）；不看实现 |
| 审查 `reviewer` | `reviewer.md` | Sonnet；涉及所有权、同步、权限、隐私时用 Opus | 只读 | 对照硬性规则和 spec 审查 diff，输出分级问题清单 |
| 实验分析 `spike-analyst` | `spike-analyst.md` | Sonnet | `docs/spikes/results/`、`tools/analysis/` | 把用户提供的真机数据整理成验证结论 |
| 运行与日志 `runner` | `runner.md` | Haiku | 只读 | 执行 `make` 系列检查，把长日志压缩成失败摘要 |
| 文档同步 `doc-keeper` | `doc-keeper.md` | Haiku | `docs/`、`CHANGELOG.md` | 机械性的文档同步：勾选、状态卡、CHANGELOG、链接 |
| 代码检索 | 内置 `Explore` | Haiku | 只读 | 处理“X 在哪里 / 谁调用 Y”这类查找，只回结论 |

约束：

- subagent 不能再派 subagent，彼此也不直接对话，一切经过主 Agent。
- “能写”一栏是约定，不是硬隔离。主 Agent 在任务单里写明文件范围，验收时用 `git diff --stat` 核对有没有越界。
- **Unity 工程同一时间只允许一个 Agent 改动。** Unity Editor 会锁定工程，`Library/` 也不能共享。

## 2. 模型选择

| 级别 | 用于 |
|---|---|
| Haiku | 机械、只读、可核对的事：跑命令、摘要日志、勾选文档、查找文件 |
| Sonnet（默认） | 边界清晰的实现、按 AC 写测试、常规审查、实验数据整理 |
| Opus | 切片规划；所有权、租约、同步、分叉合并；权限与隐私；跨模块契约（Abstractions、schema）；同一任务失败两次后重派 |

纯文案、单个常量这类小改动，主 Agent 自己做，不派人。

## 3. 通信

### 3.1 通信矩阵

| 发送方 → 接收方 | 渠道 | 格式 |
|---|---|---|
| 主 Agent → subagent | Agent 调用的 prompt | 任务单（§3.2） |
| subagent → 主 Agent | subagent 的最后一条消息 | 回执（§3.3） |
| 主 Agent → 原 subagent（返工） | `SendMessage` 续接 | 只写差异：问题清单和期望 |
| 会话 ↔ 会话 | `SendMessage`（会话 ID） | 协作消息（§3.4），附文件路径 |
| Agent → 用户（需要真机） | `docs/handover/device-tests.md` | 设备验证单（§3.5） |
| Agent → 用户（需要决定） | `docs/quality/open-questions.md`，同时在对话里提问 | Q 条目 |
| 任何人 → 后来者 | 状态卡、交接卡、ADR、规格 | 见 §6 |

### 3.2 任务单（主 Agent → subagent）

subagent 看不到主会话的上下文，任务单必须能独立读懂，而且只给需要的东西：

```
任务：<切片或验证项>-T<编号> <一句话>
要读：<具体文件和节号，最多 5 个>
可改：<目录或文件>
不可改：<明确排除的范围>
契约：<涉及的 schema、Abstractions 接口；没有就写“无”>
验收：<AC 编号和判定方式，例如 "make core-test 全绿，覆盖 S03-AC-01~04">
约束：<相关的 AGENTS.md 硬性规则条号>
已知：<前序 Agent 的结论摘要，不贴原始日志>
```

### 3.3 回执（subagent → 主 Agent）

所有 subagent 的最后一条消息都用同一个格式。主 Agent 只读回执，不读执行过程：

```
结果：完成 / 部分完成 / 受阻
改动：<文件列表>
验证：<命令 → 退出码，通过数/失败数>
偏差：<与任务单不一致的地方及原因>
待定：<需要用户决定的问题；没有就写“无”>
设备验证：<需要真机确认的项及 DT 编号；没有就写“无”>
```

### 3.4 协作消息（会话 ↔ 会话）

只用于当下的协调，一条不超过 5 行：

```
[SL] <类型> · <切片或验证项> · <发送方会话名>
<正文：结论、提交号、文件路径>
```

| 类型 | 用途 | 示例 |
|---|---|---|
| `通知` | 告知事实 | `已提交 3f2a1c0，Abstractions 新增 IClock，你那边重新拉取` |
| `请求` | 请对方做一件事 | `提交前 diff 一下 schema/events/，我也改了` |
| `回复` | 回答请求 | `已确认，无冲突` |
| `占用` | 声明独占资源 | `占用 unity/ 与头显，预计 2 小时` |
| `释放` | 归还资源 | `释放 unity/` |

消息里不贴长日志和代码。用户在某个会话里做的决定，由那个会话写进文件，转述时引用文件位置。

### 3.5 设备验证队列

Agent 不能操作头显。需要真机的步骤都写进 [device-tests.md](../handover/device-tests.md)，由用户执行：

1. `unity-dev` 或主 Agent 新增一条 `DT-NNN`：写明构建方式、操作步骤、要记录的数据、通过条件。
2. 用户在真机上执行，把结果（数字、截图路径、录制文件路径）回报给任意会话。
3. 收到结果的会话运行 `/devtest`，把结果写入对应的实验记录或切片 `tasks.md`，并把该 DT 标为完成。
4. 涉及 AC 的 DT 没有结果前，切片不能验收。

## 4. 切片的标准流程

```mermaid
flowchart TD
  U[用户提需求] --> M1[主 Agent：确认范围与决策]
  M1 --> P[slice-planner：spec / plan / tasks]
  P --> M2[主 Agent：审阅并冻结；待定项进 open-questions]
  M2 --> C[core-dev：先落契约<br/>Abstractions 接口 + schema]
  C --> T[test-author：AC 测试（预期红）]
  C --> I1[core-dev：实现]
  C --> I2[unity-dev / integration-dev：适配层]
  T --> R1[runner：make verify]
  I1 --> R1
  I2 --> R1
  R1 -->|失败| X[发回原 Agent 修]
  X --> R1
  R1 -->|通过| RV[reviewer：审 diff]
  RV -->|有必须改| X
  RV --> DT{需要真机?}
  DT -->|是| Q[设备验证队列 → 用户执行]
  Q --> D
  DT -->|否| D[doc-keeper：tasks / CHANGELOG / 状态卡]
  D --> A[主 Agent：DoD 验收并提交]
```

- **契约先行**：先定接口和 schema，`test-author` 与实现者才能并行开工。schema 同时是 C#、TS、Python 之间的契约。
- **返工找原来的人**：用 `SendMessage` 续接原 subagent，它还保留着上下文。
- **最多并行 3 个**，而且只并行文件不重叠的任务；可能改到同一批文件的，给后派的那个加 `isolation: "worktree"`，或者改为串行。
- **小改动**（一两个文件，不涉及契约）：主 Agent 直接改，派 `runner` 检查后自己验收。

## 5. 验证项（M0）的流程

1. 运行 `/spike SPxx`，读 [m0-plan.md](../spikes/m0-plan.md) 中该项的一节。
2. 需要写代码的部分（实验场景、录制工具、分析脚本）照 §4 的方式派发，但可以跳过 spec 和 plan；实验代码放在 `unity/Assets/Spikes/` 或 `tools/`。
3. 生成设备验证单，等用户在真机上执行。
4. `spike-analyst` 依据数据写 `docs/spikes/results/SPxx-<简称>.md`（模板 [spike-result.md](../templates/spike-result.md)）。
5. 主 Agent 和用户确认结论（通过、降级或不可行）；需要修改规格的，在规格 §19 登记。

## 6. 文件里的共享状态

一周后还有人需要知道的，写进文件；只在当下有用的，发消息。

| 内容 | 位置 | 谁维护 |
|---|---|---|
| 切片进度、已定决定、踩过的坑、未提交改动、阻塞 | 切片 `tasks.md` 顶部的**状态卡**（≤15 行） | 负责该切片的会话，每次停下前更新 |
| 不属于任何切片的事：进行中的会话、资源占用、待用户决定的事 | [main-session.md](../handover/main-session.md)（保持一屏以内） | 主会话 |
| 待真机执行的步骤 | [device-tests.md](../handover/device-tests.md) | 新增者、执行者 |
| 待用户决定的取舍 | [open-questions.md](../quality/open-questions.md) | 提出者 |
| 技术选型 | [adr/](adr/) | 主 Agent（经用户同意） |
| 规格与产品决策 | [PROJECT_SPEC.md](../PROJECT_SPEC.md) §19 | 主 Agent（经用户同意） |
| 跨会话的个人偏好（语言、署名等） | Agent 记忆 | 各 Agent |

## 7. 会话与交接

- **一个切片或验证项对应一个会话**，结束于一次提交，把提交号回报给主会话。
- 新会话只读：AGENTS.md（自动加载）、该切片的状态卡和 spec、任务单点名的章节。**不读旧会话的对话记录。**
- **换主会话**：旧会话运行 `/handoff`（提交、更新状态卡和交接卡），新会话运行 `/takeover`（读交接卡，用 5 行以内汇报）。有子会话还在运行、或者有改动没提交时，不换。
- **并行隔离**：
  - 改代码的会话各开一个 git worktree；
  - Unity 工程和头显都是独占资源，用 `占用` / `释放` 消息声明，并记在交接卡里；
  - 同时运行的会话不超过两个。
- 新会话问出文件里没有的问题，说明那件事该补进状态卡或交接卡。

## 8. 主 Agent 的验收证据

主 Agent 不重做 subagent 的工作，但必须亲自拿到下面这些证据：

1. `git diff --stat`：改动都在任务单允许的范围内。
2. `make verify` 的退出码（输出很长时交给 `runner` 摘要）。
3. 每个 AC 至少对应一个测试（测试名或注释里写有 AC 编号）；需要真机的 AC 有 DT 结果。
4. `reviewer` 的清单里没有未处理的“必须改”。
5. 提交信息引用了 ID，并且没有 Agent 署名（规则 10）。

## 9. 控制费用

- 任务单只给文件和节号，不让 subagent 自己去“先读一遍 docs”。
- 长日志一律交给 `runner` 压缩。
- 查找类问题优先用 `Explore`。
- 返工续接原 subagent，不冷启动新的。
- 主会话变长后，先把结论写进文件，再换会话；不要依赖上下文压缩。
