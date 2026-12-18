# Windows 开发环境与迁移指南

> 状态：生效 · 更新：2026-12-18 · 关联：[user-preferences.md](user-preferences.md)、[main-session.md](main-session.md)、DT-001

从 2026-12-18 起，项目全部在 Windows 上开发，Linux 端不再使用。GitHub 仓库 `luosky6/Spatial-Life` 是唯一的数据来源：Linux 上的工作都已推送，Windows 上 clone 后即可接手。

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

1. 用 Claude Code 打开仓库目录。`CLAUDE.md` 会自动加载 `AGENTS.md` 和 [user-preferences.md](user-preferences.md)。
2. 输入 `/takeover`：新主会话读交接卡和状态卡，用 5 行以内汇报进度与待决定事项。
3. 新主会话登记为协调者：`python scripts/coord.py register --name main --harness claude-code --model claude-opus-5-5 --scope 协调与验收 --coordinator`。协调通道 `.coord/` 不进 git，Windows 上从空白开始。
4. 第一次新开 worktree 会话时，Claude Desktop 可能要求先信任该仓库：在被启动的会话里点 **Trust repository**。

## 5. 迁移时留在 Linux 上、不会带过来的东西

- Agent 的本地记忆（`~/.claude`）：其中的偏好已整理进 [user-preferences.md](user-preferences.md)。
- `.coord/` 协调通道的运行状态：只是临时状态；需要长期保留的部分已归档或写进交接卡。
- 已合并分支的本地 worktree：内容都已在 `main` 上。

## 6. Windows 上的注意事项

- 在 Windows 安全中心为仓库目录（尤其 `unity/Library/`）添加排除项，可以明显加快 Unity 导入和编译。
- Unity 工程只在 Windows 上打开，不要再从 Linux 挂载 NTFS 分区修改它。
- 文档和脚本说明里的 `python3` 命令，在 Windows 上如果不可用就换成 `python`（Makefile 和提交钩子已自动探测）。
- 头显通过 USB 连接后，在头显内允许 USB 调试；Quest Link 需要在头显设置中开启。
