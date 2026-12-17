---
description: 执行一个 M0 验证项：读计划中对应的一节，拆出代码任务和设备验证单
argument-hint: <SPNN>
---

这个会话执行验证项 $1，按 `docs/architecture/agent-collaboration.md` §5 工作。

1. 只读 `docs/spikes/m0-plan.md` 中 $1 的一节，以及它依赖项的结果文档（`docs/spikes/results/`，如果已存在）。
2. 列出需要写的代码（实验场景放在 `unity/Assets/Spikes/$1/`，工具放在 `tools/`），以及需要我在真机上执行的步骤，先给我看计划，等我确认。
3. 确认后实现代码，并把真机步骤按模板登记到 `docs/handover/device-tests.md`。
4. 我回报数据后，派 `spike-analyst` 写 `docs/spikes/results/$1-<简称>.md`，由我确认结论。

$ARGUMENTS
