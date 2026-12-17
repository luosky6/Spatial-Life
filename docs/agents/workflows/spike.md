# 流程：spike — 执行一个 M0 验证项

> 状态：生效 · 更新：2026-12-17 · 关联：agent-collaboration.md §3、§5~§7 · 适用：任何 harness（Claude Code 中用同名指令触发；其他 harness 把本文件作为指令执行，参数手动替换）

参数：<SPNN>

1. **登记**：`coord.py register --scope <SPNN>`；需要头显或 `unity/` 时先 `claim`。
2. **只读**：`docs/spikes/m0-plan.md` 中该项的一节，以及它依赖项的结果文档（`docs/spikes/results/`，如已存在）。
3. **计划**：列出要写的代码（实验场景放在 `unity/Assets/Spikes/<SPNN>/`，工具放在 `tools/`）和真机步骤，先给用户看，等用户确认。
4. **实现**：确认后编写代码，并按模板把真机步骤登记到 `docs/handover/device-tests.md`。提交前在 `docs/handover/worklog.md`（结果文档建立后改记到结果文档的“执行记录”）新增一行，写明 harness 和模型。
5. **结论**：用户回报数据后，由 `spike-analyst` 角色写 `docs/spikes/results/<SPNN>-<简称>.md`，结论由用户确认。完成后释放资源并 `leave`。
