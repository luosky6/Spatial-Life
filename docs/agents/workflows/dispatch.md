# 流程：dispatch — 协调者派发任务与验收

> 状态：生效 · 更新：2026-12-18 · 关联：agent-collaboration.md §1、§3、§7、§8、[user-preferences.md](../../handover/user-preferences.md) §3、[machines.md](../../handover/machines.md) · 适用：协调者（Claude Code 中用新会话实现；其他 harness 用各自的子会话或请用户手动开会话）

协调者不亲自实现，只派发、验收、合并。一个切片或验证项的一个阶段（起草规格 / 实现 / 返工）对应一个执行会话。

## 1. 派发

0. **定机器**：按 [machines.md](../../handover/machines.md) 决定在哪台机器执行（涉及 `unity/` 的在 `pc`）。在本机执行就按下面开会话；在另一台机器执行，就把任务单写进切片状态卡或 `main-session.md` 的工作项表，推送后请用户在那台机器上开会话，让它读工作项表和状态卡接手。
1. **定范围与模型**：起草 spec / plan、定契约、高风险的工作用 T1；按冻结计划实现用 T2；机械性工作用 T3（能力档对照见 [docs/agents/README.md](../README.md)）。同时运行的执行会话不超过 2 个，文件不能重叠。
2. **开会话**：
   - Claude Code（桌面应用）：用 `start_session`，`context` = `fresh`，`use_worktree` = `true`（每个会话独立的 worktree 和分支），`model` 按上一步选择，`wake_when_done` = `true`。第一次在某个仓库开 worktree 会话时，用户要在被启动的会话里点 **Trust repository**，否则任务送不到。
   - 其他 harness：把下面的任务说明交给用户，由用户开会话粘贴。
3. **任务说明（brief）必须包含**：
   - `background`：项目一句话介绍、相关约束（core 纯 C# 9、模块边界、已批准和未批准的事项）、协调者是谁、无署名和执行记录要求；
   - `prompt`：登记命令（`coord.py register --name <会话名> --harness … --model … --scope <ID>`）、要 claim 的资源、**只读哪些文件**（具体到节号）、要产出什么、哪些事必须停下来问、提交规则（ID 前缀、每个提交写执行记录、`make verify` 全绿、收尾时推送自己的工作分支、不合并不推送 `main`）、收尾（释放 claim、`coord.py post --to main`、`leave`、回执格式）；
   - 完成标准：一句话写清楚。
4. **记录**：在协调通道用 `coord.py note --name <协调者会话名> …` 记一行派发了什么，并在 `main-session.md` 的工作项表新增或更新一行（ID、执行会话、机器、分支）。

## 2. 验收（执行会话回报后）

在执行会话的 worktree 里（路径用 `git worktree list` 查看）逐项检查，证据要求见 agent-collaboration.md §8：

1. **门禁**：`python3 scripts/check_commit_msg.py --range main..HEAD` 与 `python3 scripts/check_records.py --range main..HEAD` 退出码为 0；`git log --format=%B main..HEAD` 中没有 `Co-Authored-By` / `Generated with`；作者和提交者都是 luosky6。
2. **范围**：`git diff --stat main...HEAD`，改动都在任务允许的范围内；越界的部分要么有用户批准，要么退回。
3. **质量**：`make verify` 全绿；逐条核对 AC 与测试名；抽查关键代码。
4. **高风险加审**：涉及存档格式、同步、权限、隐私、schema 时，启动 `reviewer` 子 Agent（T1，优先另一个模型家族）只读审查，要求输出“必须修 / 建议修 / 可忽略”并附文件行号。
5. **冲突预检**：`git merge-tree --write-tree --name-only main <分支>`，没有冲突文件名输出即可合并。
6. **返工**：问题发回**原执行会话**（`SendMessage`，`to` 为该会话 ID），逐条写明决定和要补的测试；不要冷启动新会话。返工后重复本节。

## 3. 汇报、合并、推送

1. 向用户汇报：通过与否、偏差和你的判断、需要用户决定的事（逐条，带推荐）。
2. **合并前问用户**。同意后在主工作区：`git merge --no-ff -m "Merge <ID> <内容>" <分支>`；需要时补文档（spec 澄清、ADR、切片状态、worklog 一行），再 `make verify`、提交（提交信息以 `DOC:` 等前缀开头，无署名）。
3. **推送 `main` 前问用户**，每次单独确认（用户也可能一次性授权，例如“修好后合并推送”）；工作分支不用问。推送后用 `gh run list --limit 1` 确认 CI 通过。
4. **清理**：`git worktree remove <路径>`，`git branch -d <分支>`（只删已合并的分支）。
5. 更新 [main-session.md](../../handover/main-session.md) 的工作项表（合并后删除该行）、“当前进度”和“运行中的会话”。已合并的远端工作分支问用户后删除。
