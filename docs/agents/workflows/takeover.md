# 流程：takeover — 新协调者接手

> 状态：生效 · 更新：2026-12-18 · 关联：agent-collaboration.md §3、§5~§7 · 适用：任何 harness（Claude Code 中用同名指令触发；其他 harness 把本文件作为指令执行，参数手动替换）

1. **登记**：先运行 `python3 scripts/coord.py status`。如果已有协调者且仍在线，停下来问用户；否则执行 `python3 scripts/coord.py register --name <会话名> --harness <harness> --model <模型> --coordinator`。
2. **只读这些**：AGENTS.md 与 `docs/handover/user-preferences.md`（Claude Code 自动加载）、`docs/handover/main-session.md`、`docs/quality/open-questions.md`、`docs/handover/device-tests.md` 的“待执行”一节、交接卡点名的切片状态卡，以及 `python3 scripts/coord.py inbox --name <会话名>`。不通读 `docs/`，不读旧会话的对话记录。
3. **核对**：用 `git log -1 --oneline` 和 `git status --short` 核对交接卡记录的提交号和未提交改动；不一致的地方要指出来。
4. **汇报**：用 5 行以内告诉用户：当前进度、待用户决定的事、待用户执行的真机验证、未处理的协调消息、下一步建议。然后等用户指示。之后的派发与验收按 [dispatch](dispatch.md) 执行。
