# 开发机与分工

> 状态：生效 · 更新：2026-12-22 · 关联：[user-preferences.md](user-preferences.md)、[main-session.md](main-session.md)、agent-collaboration.md §3.6、§7 · 来源：用户 2026-12-18 决定（双机分工全部按推荐）

用户有两台开发机，均装 Windows；笔记本 `nb` 另有 Linux 双系统。不同机器上的 Agent 会话彼此看不到对方的对话、本地记忆和 `.coord/`，**唯一共享的是 GitHub 仓库**。本文是跨机器协作的单一出处：哪台机器做什么、协调者现在在哪、哪些资源被哪台机器占着。换机器、换协调者时随交接卡一起更新并推送。

## 1. 机器

| 代号 | 机器 | 配置要点 | 负责 | 会话名前缀 |
|---|---|---|---|---|
| `nb` | 笔记本（主机名 `DESKTOP-D61AFP1`） | Ryzen 7 8840U / 可用内存约 12.8 GB / Radeon 780M 核显 / 1 TB NVMe | core、文档、`bridge-dsh/`、`sidecar/`、`tools/`、Agent 协调 | `nb-` |
| `pc` | 台式机（待登记主机名） | 待登记（显卡型号决定能否用 Quest Link） | Unity 工程、APK 构建、Quest Link 预览、DT 真机验证、`unity/` 的全部改动 | `pc-` |

- 新机器按 [windows-setup.md](windows-setup.md) 初始化后，由那台机器上的会话把本表补全。
- **只要不需要独显就在 `nb` 上做**（用户 2026-12-18）；需要 Unity 编辑器、Quest Link 或头显的在 `pc` 上做。

- **`nb` 当前运行 Linux**（用户 2026-12-22 决定）：先在 Linux 上做不需要 Unity 和头显的切片，做完再一起交接回 Windows。两个系统是同一台机器，不会同时运行，工作区各自独立，切换系统前必须推送。

### 环境状态

| 机器 | 已装 | 没装 / 已知问题 |
|---|---|---|
| `nb` | Git、gh（已登录 luosky6）、uv、.NET SDK 10、make、Python 3.14（`C:\Users\Sky\dev-tools\python`）、Unity Hub 4.x（已激活个人许可证）、winget 1.30 | 不装 Unity 编辑器；核显用不了 Quest Link |
| `nb`（Linux） | git、git-lfs、gh（已登录 luosky6）、uv、.NET SDK 10、make、Python 3 | 无 Unity；工作区 `/home/sky/Spatial Life` |
| `pc` | 待登记 | 待登记 |
- 会话名带机器前缀（如 `nb-main`、`pc-s03-unity`），在执行记录和工作项表里一眼能看出在哪台机器上。

## 2. 协调者

- **当前协调者**：`nb-main`（笔记本的 Linux 系统，claude-code / claude-opus-5-6），自 2026-12-22 起；此前（2026-12-18 起）在同一台笔记本的 Windows 系统上。
- 同一时间只有一个协调者。另一台机器上只运行执行会话，按任务单干活，不自己派发、不合并 main。
- 协调者换机器：旧机器执行 [handoff](../agents/workflows/handoff.md)（推送），新机器 `git pull` 后执行 [takeover](../agents/workflows/takeover.md)，并改上面这一行。

## 3. 资源占用（跨机器）

本机内的占用仍用 `coord.py claim`；跨机器的占用记在这里，用完删除。

| 资源 | 占用机器 | 说明 |
|---|---|---|
| `unity/` 整个目录 | `pc` | 长期规则：只在台式机上改（ProjectSettings、`.meta` 合并易冲突）；笔记本只读 |

## 4. 跨机器的规则

1. **GitHub 是唯一的跨机器通道**：任务单、回执、状态卡、交接卡都写进仓库，随分支推送；`.coord/` 只管本机会话。
2. **工作分支推送不用逐次问**：执行会话收尾时推送自己的工作分支（非 `main`）。合并到 `main`、推送 `main` 仍然每次先问用户（[user-preferences.md](user-preferences.md) §3）。
3. **任务单写明执行机器**（agent-collaboration.md §3.2 的“机器”一栏）。派到另一台机器的任务，由协调者把任务单写进切片状态卡或 `main-session.md` 的工作项表并推送，用户在那台机器上开会话执行。
4. **同一个切片同一时间只在一台机器上做**；工作项表里的“机器”一栏就是占用记录。
5. 开工前先 `git fetch` 并读 [main-session.md](main-session.md) 的工作项表；收工前推送分支并更新对应行。
