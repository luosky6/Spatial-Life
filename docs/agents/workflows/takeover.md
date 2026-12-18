# 流程：takeover — 新协调者接手

> 状态：生效 · 更新：2026-12-18 · 关联：agent-collaboration.md §3、§5~§7、[machines.md](../../handover/machines.md) · 适用：任何 harness（Claude Code 中用同名指令触发；其他 harness 把本文件作为指令执行，参数手动替换）

1. **同步与登记**：先 `git fetch`，确认本地 `main` 与 `origin/main` 一致（落后时问用户后 `git pull`）。读 `docs/handover/machines.md`：当前协调者在另一台机器上且没有交接时，停下来问用户。再运行 `python3 scripts/coord.py status`：本机已有协调者且仍在线，也停下来问用户；否则执行 `python3 scripts/coord.py register --name <机器前缀>-main --harness <harness> --model <模型> --coordinator`。
2. **只读这些**：AGENTS.md 与 `docs/handover/user-preferences.md`（Claude Code 自动加载）、`docs/handover/main-session.md`、`docs/handover/machines.md`、`docs/quality/open-questions.md`、`docs/handover/device-tests.md` 的“待执行”一节、交接卡点名的切片状态卡，以及 `python3 scripts/coord.py inbox --name <会话名>`。不通读 `docs/`，不读旧会话的对话记录。
3. **核对**：用 `git log -1 --oneline` 和 `git status --short` 核对交接卡记录的提交号和未提交改动。再逐行核对**进行中的工作项表**：分支在 `origin` 上存在（`git ls-remote --heads origin <分支>`），最新提交与表中、与该切片状态卡一致；标为未推送的行，确认是否就在本机。不一致的地方要指出来。
4. **汇报**：用 5 行以内告诉用户：当前进度、进行中的工作项（ID、机器、核对结果）、待用户决定和等用户做的事（含真机验证）、未处理的协调消息、下一步建议。交接卡“接手须知”里的事项照做，不必复述。接手后遇到文件里没有、却影响任务的问题，说明上次 handoff 漏了：问用户，并把答案补进对应文档。然后等用户指定接哪个工作项（例如“接 S02”），从该行的分支和状态卡继续。之后的派发与验收按 [dispatch](dispatch.md) 执行。
