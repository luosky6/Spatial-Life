# 流程：handoff — 换协调者前收尾

> 状态：生效 · 更新：2026-12-17 · 关联：agent-collaboration.md §3、§5~§7 · 适用：任何 harness（Claude Code 中用同名指令触发；其他 harness 把本文件作为指令执行，参数手动替换）

1. **运行中的会话**：执行 `python3 scripts/coord.py status`。还有其他会话在线或持有资源时，先停下来告诉用户，等用户决定。
2. **提交**：查看 `git status`。已完成的改动，先跑 `make verify`，在执行记录里补行（切片 `tasks.md` 或 `docs/handover/worklog.md`，写明 harness 和模型），再提交；提交信息引用 ID，不加任何 Agent 署名。没做完的改动写进对应状态卡的“未提交改动”。推送前先问用户。
3. **状态**：把进行中的切片和验证项的状态卡更新到当前。
4. **交接卡**：更新 `docs/handover/main-session.md`：当前进度和最新提交号、运行中的会话与资源占用、等用户决定的事。删掉已处理的条目，保持一屏以内，“更新”日期改为今天。
5. **归档通信**：执行 `python3 scripts/coord.py archive`，把协调日志归档到 `docs/handover/comms/`，与交接卡一起提交。
6. **离线**：释放自己的资源，执行 `python3 scripts/coord.py leave --name <会话名>`。
7. 用户在本次对话里提出的长期偏好，写进本 harness 的记忆机制（如果有），不写进交接卡。

最后用 3 行告诉用户：最新提交号、交接卡改了什么、是否可以换会话。
