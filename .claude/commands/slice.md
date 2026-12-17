---
description: 开一个只做单个切片的会话：读该切片的状态卡后继续
argument-hint: <切片目录名，如 S03-event-log> [这次要做什么]
---

这个会话只做切片 $1，按 `docs/architecture/agent-collaboration.md` §4、§7 工作。

先读：`docs/slices/$1/tasks.md`（先看顶部状态卡）和同目录的 `spec.md`；再读任务单点名的章节。不要通读规格和 `docs/`。如果切片目录不存在，停下来问我。

这次的要求：$ARGUMENTS

每次停下前更新状态卡。需要真机的步骤登记到 `docs/handover/device-tests.md`。完成后先跑 `make verify` 再提交，提交信息引用切片编号，不加任何 Agent 署名；推送前先问我。
