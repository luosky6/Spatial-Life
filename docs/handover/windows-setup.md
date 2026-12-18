# Windows 开发环境与迁移指南

> 状态：生效 · 更新：2026-12-18 · 关联：[user-preferences.md](user-preferences.md)、[main-session.md](main-session.md)、[machines.md](machines.md)、DT-001

从 2026-12-18 起，项目全部在 Windows 上开发，Linux 端不再使用。GitHub 仓库 `luosky6/Spatial-Life` 是唯一的数据来源：Linux 上的工作都已推送，Windows 上 clone 后即可接手。

**最快路径**：先按 §1 装好工具，用 Claude Code 打开一个空目录（如 `D:\dev`），发一句“clone https://github.com/luosky6/Spatial-Life.git 到 D:\dev\Spatial-Life，然后按仓库里的 docs/handover/windows-setup.md 完成 §2、§3”。完成后用 Claude Code 重新打开 `D:\dev\Spatial-Life`，按 §4 让它接手。

## 1. 安装工具

在 PowerShell 中用 winget 安装（包名以 `winget search <名称>` 的结果为准；也可以去官网下载安装包）：

```powershell
winget install Git.Git GitHub.cli astral-sh.uv Microsoft.DotNet.SDK.10 ezwinports.make Unity.UnityHub
```

| 工具 | 用途 | 说明 |
|---|---|---|
| Git for Windows | git、git-lfs、Git Bash | 安装时保持默认；git-lfs 已内置 |
| GitHub CLI | 登录 GitHub | 安装后执行 `gh auth login`，登录 luosky6 账号 |
| Python 3（python.org 安装包） | 检查脚本、提交钩子 | 勾选 “Add python.exe to PATH”；在“设置 → 应用 → 高级应用设置 → 应用执行别名”中关掉 `python.exe` / `python3.exe` 的商店别名 |
| uv | `make check-config` | — |
| .NET SDK 10 | `make core-test` | — |
| make | `make verify` 等命令 | 在 **Git Bash** 中使用；Makefile 依赖 bash |
| Unity Hub + Unity 6.3 LTS | Unity 工程 | 安装时勾选 Android Build Support、Android SDK & NDK Tools、OpenJDK |
| Meta Quest Link | Editor 内直接在头显预览 | Meta 官网下载 |
| Meta Quest Developer Hub | 装包、日志、性能工具 | Meta 官网下载 |
| Claude Code | Agent 协作 | 桌面应用或 CLI 均可 |

## 2. clone 与初始化

放在路径短、不含中文和空格、**不在 OneDrive 同步目录**里的位置（Unity 对长路径敏感），例如 `D:\dev`。在 Git Bash 中执行：

```bash
cd /d/dev && git clone https://github.com/luosky6/Spatial-Life.git && cd Spatial-Life
```

```bash
git config core.longpaths true && git config core.autocrlf false && make setup
```

```bash
git config user.name luosky6 && git config user.email 166305797+luosky6@users.noreply.github.com
```

- `make setup` 启用提交钩子（无署名检查、执行记录检查）和 git-lfs。
- 换行符由 `.gitattributes` 统一为 LF，所以关闭 `autocrlf`。
- 提交身份必须是上面这个 noreply 地址（[user-preferences.md](user-preferences.md) §4）。

## 3. 自检

```bash
make verify
```

期望：`check_docs` 0 错误、`check_config` 0 错误、core 测试全部通过。再试一次协调通道：

```bash
make coord
```

如果提交钩子报 “Python 3 not found”，说明 Python 不在 PATH 上，或者被商店别名挡住了（见 §1）。

## 4. 让 Claude 接手

1. 用 Claude Code 打开**仓库目录**（`D:\dev\Spatial-Life`），不要打开它的上级目录：这样 `CLAUDE.md` 才会自动加载 `AGENTS.md` 和 [user-preferences.md](user-preferences.md)。
2. 把下面这段发给它：

```text
你来接手 SpatialLife 的主会话（协调者）。我已从 Linux 全部迁到 Windows。
1. 按 docs/handover/windows-setup.md 检查初始化是否完成（钩子、git-lfs、提交身份、longpaths、autocrlf），缺的工具列给我装，不要自己装。
2. 运行 make verify 和 make coord。Windows 兼容改动没在真机跑过，报错先告诉我原因和改法再修。
3. 然后执行 /takeover，登记为协调者，用 5 行以内告诉我进度、下一步和需要我决定的事。
```

3. 第一次新开 worktree 会话时，Claude Desktop 可能要求先信任仓库：在被启动的会话里点 **Trust repository**，然后告诉协调者重新启动该会话。

## 5. 工作逻辑与流程（交接核对清单）

接手后的协调者按下面的方式工作；每一项的权威出处在右列，冲突时以出处为准。

| 方面 | 做法 | 出处 |
|---|---|---|
| 角色分工 | 主会话是协调者，只派发、验收、合并，不亲自实现；用户负责真机验证和决策 | [user-preferences.md](user-preferences.md) §3 |
| 派发 | 每个任务开一个新的 fresh 会话（独立 worktree 和分支），按能力档选模型，brief 写清只读文件、产出、停下来问的条件和收尾 | [dispatch.md](../agents/workflows/dispatch.md) §1 |
| 验收 | 门禁脚本、改动范围、`make verify`、逐条 AC、冲突预检；高风险改动加 T1 只读审查；返工发回原会话 | [dispatch.md](../agents/workflows/dispatch.md) §2、[agent-collaboration.md](../architecture/agent-collaboration.md) §8 |
| 合并与推送 | 合并前、推送前都先问用户；推送后确认 CI；清理 worktree 和已合并分支 | [dispatch.md](../agents/workflows/dispatch.md) §3 |
| 决策 | 多项决策逐条给推荐、代价、待确认问题；用户的决定写回规格 §19、切片 spec §9 或 open-questions | [user-preferences.md](user-preferences.md) §2 |
| 留档 | 每个改动在执行记录写 harness 和模型；docs 以外的改动没有记录会被钩子和 CI 拦截 | AGENTS.md 规则 11、[agent-collaboration.md](../architecture/agent-collaboration.md) §6 |
| 通信 | 同 harness 用原生消息，结论用 `coord.py note` 留一行；跨 harness 只用 `coord.py` | AGENTS.md 规则 12 |
| 真机 | Agent 写设备验证单（DT），用户执行并回报，再由 `/devtest` 写入记录 | [device-tests.md](device-tests.md)、`devtest` 流程 |
| 交接 | 换主会话前 `/handoff`（更新交接卡、归档协调记录），新会话 `/takeover` | [handoff.md](../agents/workflows/handoff.md)、[takeover.md](../agents/workflows/takeover.md) |

**当前状态与下一步**见 [main-session.md](main-session.md)：S01 已实现；下一步用户做 DT-001（Windows 版），协调者派 S02（起草规格用 T1，实现用 T2），之后 S05、S11 并行。

**已经踩过的坑**（新会话不必再踩）：

- YAML 1.1 会把 `off`、`on`、`yes`、`no` 解析成布尔值，配置枚举值用 `disabled` 之类（ADR-0002）。
- 会话 worktree 在 `.claude/worktrees/` 下，文档检查已跳过它们。
- 执行会话的 brief 写得越具体越省钱：只给文件和节号，不让它“先读一遍 docs”。
- 已发布的存档 schema 不能改，只能新增迁移；存储相关改动合并前必须审查。
- Unity Hub 4.x 是 MSIX 包，会自动升级，并且不再支持 `"Unity Hub.exe" -- --headless` 命令；命令行安装编辑器要用独立的 Unity CLI。正在用命令行安装时，打开 Hub 界面会触发它升级，安装就会中断。
- LTSC 版 Windows 没有 winget；手动安装 winget 后，系统会重新启用 Store 的 python 别名，要回到 §1 的设置里再关一次。

## 5.1 第二台机器（台式机）的初始化与接入

两台机器的分工见 [machines.md](machines.md)：笔记本 `nb` 做 core、文档和协调，台式机 `pc` 做 Unity 和真机。台式机按 §1～§3 装好工具、clone 并通过 `make verify` 后，用 Claude Code 打开仓库目录，把下面这段发给它（**不要**让它执行 `/takeover`，协调者在笔记本上）：

```text
你是 SpatialLife 台式机（pc）上的执行会话，协调者在笔记本上。
1. 按 docs/handover/windows-setup.md 检查初始化（钩子、git-lfs、提交身份、longpaths、autocrlf），缺的工具列给我。
2. 把本机主机名、CPU、内存、显卡型号补进 docs/handover/machines.md §1 的 pc 行。
3. git fetch 后读 docs/handover/main-session.md 的“进行中的工作项”表，列出机器为 pc 的行，等我指定接哪一项。
会话名用 pc- 前缀；收尾时推送自己的工作分支，不合并、不推送 main。
```

## 6. 迁移时留在 Linux 上、不会带过来的东西

- Agent 的本地记忆（`~/.claude`）：其中的偏好已整理进 [user-preferences.md](user-preferences.md)。
- `.coord/` 协调通道的运行状态：只是临时状态；需要长期保留的部分已归档或写进交接卡。
- 已合并分支的本地 worktree：内容都已在 `main` 上。

## 7. Windows 上的注意事项

- 在 Windows 安全中心为仓库目录（尤其 `unity/Library/`）添加排除项，可以明显加快 Unity 导入和编译。
- Unity 工程只在 Windows 上打开，不要再从 Linux 挂载 NTFS 分区修改它。
- 文档和脚本说明里的 `python3` 命令，在 Windows 上如果不可用就换成 `python`（Makefile 和提交钩子已自动探测）。
- 头显通过 USB 连接后，在头显内允许 USB 调试；Quest Link 需要在头显设置中开启。
