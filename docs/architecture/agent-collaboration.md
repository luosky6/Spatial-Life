# 多 Agent 协作规范

> 状态：生效 · 更新：2026-12-18 · 关联：全部切片与验证项 · SPEC §20 · 角色卡与流程见 [docs/agents/](../agents/README.md)，守则见 [AGENTS.md](../../AGENTS.md)

本规范回答五个问题：谁做什么（§1、§2）、彼此怎么通信（§3）、一件事按什么流程走完（§4、§5）、做过的事记在哪里（§6）、怎样跨会话、跨 harness 接续（§7）。

设计原则：

- **与 harness 无关**：规则、角色、流程都写在 `docs/` 中，任何 harness（Claude Code、Codex、Cursor 等）、任何模型都按同一套执行；harness 专属目录（如 `.claude/`）只做薄适配。
- **上下文隔离**：每个 Agent 只读自己任务需要的文件。
- **职责分离**：写代码的不给自己验收，写测试的不看实现；高风险改动优先由另一个模型族审查。
- **一切留档**：每个改动都要有执行记录（写明 harness 和模型），并由钩子和 CI 拦截检查；消息尽量留下记录。
- **真机是人的工作**：Agent 不能戴头显，需要真机的步骤一律进入设备验证队列。

## 1. 角色

角色卡在 [docs/agents/roles/](../agents/roles/)，能力档的含义和各 harness 的模型对照见 [docs/agents/README.md](../agents/README.md) §3。

| 角色 | 能力档 | 能写 | 职责 |
|---|---|---|---|
| 协调者 | T1 | 全部 | 和用户确认需求与决策；拆任务、派任务、合并结果；按 DoD 验收；提交 |
| `slice-planner` | T1 | `docs/slices/` | 起草 spec、plan、tasks；规格中的空白列为“待确认” |
| `core-dev` | T2 | `core/src/`、`schema/`（经批准） | 在模块边界内实现纯 C# 逻辑 |
| `unity-dev` | T2 | `unity/` | 表现层、设备适配层；起草设备验证单 |
| `integration-dev` | T2 | `bridge-dsh/`、`sidecar/`、`tools/` | DSH 插件、Python sidecar、录制回放与分析工具 |
| `test-author` | T2 | 各测试目录 | 依据 AC 和契约先写测试；不看实现 |
| `reviewer` | T2；高风险用 T1，并优先选另一个模型族 | 只读 | 对照硬性规则和 spec 审查 diff |
| `spike-analyst` | T2 | `docs/spikes/results/`、`tools/analysis/` | 把真机数据整理成验证结论 |
| `runner` | T3 | 只读 | 执行检查命令，压缩日志 |
| `doc-keeper` | T3 | `docs/`、`CHANGELOG.md` | 机械性的文档同步 |

约束：

- **同一时间只有一个协调者**，记在协调通道的 `sessions.md` 中（`coord.py register --coordinator` 会拒绝第二个）。协调者可以属于任何 harness。
- “能写”一栏是约定，不是硬隔离。协调者在任务单中写明文件范围，验收时用 `git diff --stat` 核对。
- **独占资源**：Unity 工程（`unity/`）、头显、正在被改动的共享契约（`schema/`、`Abstractions`），同一时间只允许一个会话持有，用 `coord.py claim` / `release` 声明。

## 2. 模型选择

- 按能力档选模型，不按名字选：T1 用于高风险推理，T2 用于常规实现，T3 用于机械工作（docs/agents/README.md §3）。
- 下列情况升到 T1 重派：涉及所有权、同步、权限、隐私、schema；同一任务失败两次；执行者回报“不确定”超过一项。
- 纯文案、单个常量这类小改动，协调者自己做，不派人。

## 3. 通信

### 3.1 渠道

| 场景 | 渠道 | 留档 |
|---|---|---|
| 协调者 → 子 Agent（同一会话内） | harness 的子 Agent 调用，内容为任务单（§3.2） | 回执要点写入执行记录（§6） |
| 子 Agent → 协调者 | 回执（§3.3） | 同上 |
| **同 harness** 的会话之间 | harness 原生消息（如 Claude Code 的 `SendMessage`） | 结论性内容（决定、计划变更、请求）再用 `coord.py note` 记一行；纯寒暄不记 |
| **跨 harness** 的会话之间（同一台机器） | **md 协调通道**（§3.4），只用这一种 | 自动记入日志，交接时归档 |
| **跨机器**的会话之间 | **GitHub 仓库**（§3.6）：任务单、回执、状态卡、交接卡随分支推送 | 本身即记录 |
| Agent → 用户（需要真机） | [device-tests.md](../handover/device-tests.md)（§3.5） | 本身即记录 |
| Agent → 用户（需要决定） | [open-questions.md](../quality/open-questions.md)，并在对话中提问 | 本身即记录 |

### 3.2 任务单（协调者 → 执行者）

执行者看不到协调者的上下文，任务单必须能独立读懂：

```
任务：<切片或验证项>-T<编号> <一句话>
角色：<角色卡名> · 能力档：<T1/T2/T3>
机器：<nb / pc，见 docs/handover/machines.md>
要读：<具体文件和节号，最多 5 个>
可改：<目录或文件>
不可改：<明确排除的范围>
契约：<涉及的 schema、Abstractions 接口；没有就写“无”>
验收：<AC 编号和判定方式>
约束：<相关的 AGENTS.md 硬性规则条号>
已知：<前序执行者的结论摘要，不贴原始日志>
```

### 3.3 回执（执行者 → 协调者）

```
结果：完成 / 部分完成 / 受阻
改动：<文件列表>
验证：<命令 → 退出码，通过数/失败数>
偏差：<与任务单不一致的地方及原因>
待定：<需要用户决定的问题；没有就写“无”>
设备验证：<需要真机确认的项及 DT 编号；没有就写“无”>
执行者：<harness> / <模型 ID>
```

协调者只读回执，不读执行过程，并把每份回执的要点登记为一行执行记录（§6）。

### 3.4 md 协调通道（跨 harness）

同一台机器上的所有会话，不论属于哪个 harness、在哪个 worktree，都共享主工作区根目录下的 `.coord/`（不进 git；通过 `git rev-parse --git-common-dir` 定位，所以在各个 worktree 里都能找到）。文件全部是 Markdown：可以用脚本操作，也可以直接阅读，必要时手工追加。

| 文件 | 内容 |
|---|---|
| `sessions.md` | 在线会话：名称、harness、模型、角色、分支、范围 |
| `claims.md` | 资源占用 |
| `inbox/<会话名>.md`、`inbox/all.md` | 发给某个会话或全体的消息，带编号 `M-YYYYMMDD-NNN` 和状态（open/done） |
| `log.md` | 以上所有操作的追加日志 |

操作统一用 `python3 scripts/coord.py`：

| 命令 | 用途 |
|---|---|
| `register` / `leave` | 会话上线、下线（下线前必须释放资源） |
| `status` | 查看在线会话、资源占用、未处理消息（也可以用 `make coord`） |
| `claim` / `release` | 占用、释放资源；已被占用时拒绝 |
| `post --type 通知/请求/回复/占用/释放/决定` | 发消息，可加 `--ref S03`、`--reply-to M-…` |
| `inbox` / `done` | 读取未处理消息、标记已处理 |
| `note` | 记录同 harness 原生消息的摘要 |
| `archive` | 把日志归档到 `docs/handover/comms/YYYY-MM.md`（交接时执行并提交） |

规则：

- 会话**开始时**执行 `register` 并读 `inbox`；**每完成一个任务**和**停下前**再读一次 `inbox`。
- 消息只写结论、提交号、文件路径，不贴长日志和代码，一条不超过 5 行。
- 用户在某个会话里做的决定，由那个会话写进相应文件（规格、ADR、open-questions），消息里只引用文件位置。
- 协调者在 `handoff` 时执行 `archive` 并提交，**通信记录因此长期保存在仓库里**。

### 3.5 设备验证队列

1. `unity-dev` 或协调者新增一条 `DT-NNN`（模板 [device-test.md](../templates/device-test.md)）：写明构建方式、步骤、要记录的数据、通过条件。
2. 用户在真机上执行，把结果回报给任意会话。
3. 收到结果的会话执行 [devtest](../agents/workflows/devtest.md) 流程，把结果写入来源文档，并标记该 DT 为完成。
4. 涉及 AC 的 DT 没有结果之前，切片不能验收。

### 3.6 跨机器协作

用户有两台开发机（笔记本 `nb`、台式机 `pc`），分工、当前协调者和跨机器资源占用见 [machines.md](../handover/machines.md)。`.coord/` 不进 git，只在本机有效，所以：

- **GitHub 是唯一的跨机器通道**。派到另一台机器的任务，协调者把任务单写进切片状态卡或 `main-session.md` 的工作项表并推送；执行会话收尾时推送自己的工作分支，回执写进状态卡。
- **工作分支（非 `main`）推送不用逐次问用户**；合并到 `main`、推送 `main` 仍然每次先问。
- 同一个切片同一时间只在一台机器上做；`unity/` 只在 `pc` 上改。
- 开工前 `git fetch` 并读工作项表，收工前推送分支并更新对应行。

## 4. 切片的标准流程

```mermaid
flowchart TD
  U[用户提需求] --> M1[协调者：确认范围与决策]
  M1 --> P[slice-planner：spec / plan / tasks]
  P --> M2[协调者：审阅并冻结；待定项进 open-questions]
  M2 --> C[core-dev：先落契约<br/>Abstractions 接口 + schema]
  C --> T[test-author：AC 测试（预期红）]
  C --> I1[core-dev：实现]
  C --> I2[unity-dev / integration-dev：适配层]
  T --> R1[runner：make verify]
  I1 --> R1
  I2 --> R1
  R1 -->|失败| X[发回原执行者修]
  X --> R1
  R1 -->|通过| RV[reviewer：审 diff<br/>高风险用另一个模型族的 T1]
  RV -->|有必须改| X
  RV --> DT{需要真机?}
  DT -->|是| Q[设备验证队列 → 用户执行]
  Q --> D
  DT -->|否| D[doc-keeper：状态卡、执行记录、CHANGELOG]
  D --> A[协调者：DoD 验收并提交]
```

- **契约先行**：先定接口和 schema，测试与实现才能并行。schema 同时是 C#、TS、Python 之间的契约。
- **返工找原执行者**：同 harness 时续接原执行者（例如 Claude Code 的 `SendMessage`），它还保留着上下文。
- **最多并行 3 个**，而且只并行文件不重叠的任务；可能重叠时，改用 worktree 隔离或串行。
- **小改动**（一两个文件、不涉及契约）：协调者直接改，检查后自己验收，但**照样要写执行记录**。

## 5. 验证项（M0）的流程

见 [spike](../agents/workflows/spike.md) 流程：读计划 → 列出代码与真机步骤 → 用户确认 → 实现并登记 DT → 用户回报数据 → `spike-analyst` 写结果文档 → 用户确认结论；需要修改规格的，在规格 §19 登记。

## 6. 留档（强制）

**原则：每个改动都必须留下执行记录，每行写明 harness 和模型。** git 的作者和提交信息里不出现 Agent（AGENTS.md 规则 10），执行者身份只记在文档里。

### 6.1 记在哪里

| 改动类型（按提交标题前缀判断） | 执行记录位置 |
|---|---|
| `SNN:` 切片 | `docs/slices/SNN-*/tasks.md` 的“执行记录”表 |
| `SPNN:` 验证项 | `docs/spikes/results/SPNN-*.md` 的“执行记录”表；结果文档建立前记在 worklog |
| `PLT` / `FIX` / `CFG` / `DOC` / `ADR-NNNN` 及其他 | [docs/handover/worklog.md](../handover/worklog.md) |

行格式（8 列，第 5、6 列为 harness、模型，不能为空或 `-`）：

```
| 时间 | 任务 / ID | 内容 | 角色 | harness | 模型 | 结果 / 提交 | 备注 |
| 2026-12-17 | S03-T02 | AC 测试 | test-author | claude-code | claude-sonnet-5-5 | 完成 · 本提交 | 覆盖 AC-01~04 |
```

- 一个任务、一份回执记一行；由子 Agent 完成的，按回执里的“执行者”填写。
- 只追加，不修改历史行；提交前不知道提交号时写“本提交”。

### 6.2 拦截

`scripts/check_records.py` 在两处执行：

- **提交钩子**（`.githooks/commit-msg`）：本地提交时检查；
- **CI**：对 push 和 PR 中的每个提交检查。

规则：凡是改动了 `docs/` 以外文件的提交，都必须在同一提交里、在 §6.1 对应的位置**新增**一行合格的执行记录，否则拦截。只改文档的提交和合并提交可以豁免。不得用 `--no-verify` 绕过。

### 6.3 其他共享状态

一周后还有人需要知道的，写进文件；只在当下有用的，发消息，但结论性的消息也要记录（§3.1）。

| 内容 | 位置 | 维护者 |
|---|---|---|
| 切片进度、已定决定、踩过的坑、未提交改动、阻塞 | 切片 `tasks.md` 顶部的**状态卡**（≤15 行） | 负责该切片的会话，每次停下前更新 |
| 不属于任何切片的事：当前进度、等用户决定的事 | [main-session.md](../handover/main-session.md)（保持一屏以内） | 协调者 |
| 会话间通信的长期记录 | `docs/handover/comms/YYYY-MM.md`（由 `coord.py archive` 生成） | 协调者，交接时提交 |
| 待真机执行的验证 | [device-tests.md](../handover/device-tests.md) | 新增者、执行者 |
| 待用户决定的取舍 | [open-questions.md](../quality/open-questions.md) | 提出者 |
| 技术选型 | [adr/](adr/) | 协调者（经用户同意） |
| 规格与产品决策 | [PROJECT_SPEC.md](../PROJECT_SPEC.md) §19 | 协调者（经用户同意） |
| 个人偏好（语言、署名等） | 各 harness 的记忆机制 | 各 Agent |

## 7. 会话与交接

- **一个切片或验证项对应一个会话**，结束于一次提交，并用协调通道把提交号回报给协调者。
- 新会话只读：AGENTS.md、自己范围内的状态卡和 spec、任务单点名的章节、自己的 `inbox`。**不读旧会话的对话记录**，跨 harness 时也读不到。
- **换协调者**：旧协调者执行 [handoff](../agents/workflows/handoff.md)（提交、更新状态卡和交接卡、归档通信、下线），新协调者执行 [takeover](../agents/workflows/takeover.md)。新旧协调者可以属于不同的 harness，也可以在不同的机器上（§3.6）。
- **交接的是工作项，不只是角色**：`main-session.md` 的“进行中的工作项”表每行一个需求（ID、状态、执行会话、机器、分支、最新提交、是否已推送、下一步）。handoff 时逐行更新并推送分支，takeover 时逐行核对分支和提交，用户指定接哪一行。
- **并行隔离**：
  - 改代码的会话各开一个 git worktree 和分支，由协调者合并；
  - Unity 工程和头显通过 `claim` 独占；
  - 同时运行的会话不超过两个（每台机器分别计）。
- 新会话问出文件里没有的问题，说明那件事该补进状态卡或交接卡。

## 8. 协调者的验收证据

1. `git diff --stat`：改动都在任务单允许的范围内。
2. `make verify` 的退出码。
3. 每个 AC 至少对应一个测试；需要真机的 AC 有 DT 结果。
4. `reviewer` 的清单里没有未处理的“必须改”；高风险改动已由 T1 审查（优先另一个模型族）。
5. 执行记录齐全，每行写明 harness 和模型；提交信息引用了 ID，没有 Agent 署名（钩子和 CI 会检查）。

## 9. 控制费用

- 任务单只给文件和节号，不让执行者自己去“先读一遍 docs”。
- 长日志交给 T3 的 `runner` 压缩；查找类问题用最便宜的检索方式。
- 返工续接原执行者，不冷启动新的。
- 协调者的会话变长后，先把结论写进文件，再换会话；不要依赖上下文压缩。
