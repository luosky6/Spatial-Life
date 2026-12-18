# 流程：slice — 只做单个切片的会话

> 状态：生效 · 更新：2026-12-18 · 关联：agent-collaboration.md §3、§5~§7、[machines.md](../../handover/machines.md) · 适用：任何 harness（Claude Code 中用同名指令触发；其他 harness 把本文件作为指令执行，参数手动替换）

参数：<切片目录名，如 S03-event-log> [这次要做什么]

0. **同步**：`git fetch`，读 `docs/handover/main-session.md` 的“进行中的工作项”表里本切片那一行。机器一栏不是本机时停下来问用户；有分支就切到该分支（`git switch <分支>`，本地没有时从 `origin` 建跟踪分支），核对最新提交与表中一致。
1. **登记**：`python3 scripts/coord.py register --name <机器前缀>-<切片小写，如 pc-s03> --harness <harness> --model <模型> --scope <切片>`，再读 `inbox`。需要独占资源（`unity/`、头显、共享文件）时先 `claim`，被占用就等待或用 `post` 协商。
2. **只读**：`docs/slices/<切片>/tasks.md`（先看顶部状态卡）和同目录的 `spec.md`，以及任务单点名的章节。不通读规格和 `docs/`。切片目录不存在就停下来问用户。
3. **工作**：按 tasks 顺序执行。每完成一项：勾选，并在“执行记录”表新增一行（时间、任务、角色、harness、模型、结果、提交、备注）；派给子 Agent 的任务，按它回执里的“执行者”填写。需要真机的步骤登记到 `docs/handover/device-tests.md`。
4. **沟通**：同 harness 的会话可以用原生消息；结论性的内容（决定、计划变更、请求）再用 `coord.py note` 记一行。与其他 harness 的会话只用 `coord.py post`。
5. **停下前**：更新状态卡。
6. **完成**：先跑 `make verify` 再提交，提交信息引用切片编号，不加任何 Agent 署名；推送自己的工作分支（不用问），不合并、不推送 `main`。最后释放资源、`leave`，回报提交号：协调者在本机就用 `post --to <协调者>`；在另一台机器就把回执写进状态卡并推送（[machines.md](../../handover/machines.md)）。
