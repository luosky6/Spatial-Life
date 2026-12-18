# Agent 接入指南（任何 harness）

> 状态：生效 · 更新：2026-12-17 · 关联：agent-collaboration.md · 适用：Claude Code、Codex、Cursor、Copilot、Gemini CLI 等

本目录是**与 harness 无关**的唯一权威版本。任何 harness 中的 Agent 都按这里的角色卡和流程工作。`.claude/agents/`、`.claude/commands/` 只是 Claude Code 的薄适配层，内容是“按本目录执行”。

## 1. 目录

| 路径 | 内容 |
|---|---|
| [roles/](roles/) | 9 张角色卡：职责、能写的范围、能力档、回执格式 |
| [workflows/](workflows/) | 6 个流程：takeover、handoff、dispatch、slice、spike、devtest |
| [`scripts/coord.py`](../../scripts/coord.py) | 跨 harness 的 md 协调通道（登记、占用资源、消息、归档） |

## 2. 新会话开工的四步（任何 harness）

1. **读规则**：`AGENTS.md`。Codex、Cursor、Copilot 等会自动读取；不会自动读取的 harness，按 §4 加一个入口文件。
2. **登记**：`python3 scripts/coord.py register --name <会话名> --harness <harness> --model <模型 ID> --scope <切片或验证项>`。
3. **找到要做的事**：协调者执行 [takeover](workflows/takeover.md)，之后按 [dispatch](workflows/dispatch.md) 派发与验收；执行者按协调者给的任务单，或执行 [slice](workflows/slice.md) / [spike](workflows/spike.md)。
4. **留下记录**：每个改动都在执行记录中写一行，必须写明 harness 和模型，否则提交会被拦截（agent-collaboration.md §6）。

harness 名称统一用小写短名：`claude-code`、`codex`、`cursor`、`copilot`、`gemini-cli`；模型写完整的模型 ID。

## 3. 能力档与模型对照

角色卡只写能力档，不写具体模型。各 harness 首次接入时，由用户或协调者在本表补一行（需要用户同意）。

| 能力档 | 用于 | claude-code | （其他 harness 接入时补充） |
|---|---|---|---|
| **T1** | 规划；所有权、同步、权限、隐私、schema 等高风险设计与审查；失败两次后的重派；最终验收 | claude-opus-5-5 | |
| **T2** | 边界清晰的实现、按 AC 写测试、常规审查、实验数据整理 | claude-sonnet-5-5 | |
| **T3** | 机械、只读、可核对的事：跑命令、摘要日志、同步文档 | claude-haiku-5-5 | |

**跨模型族审查**：T1 级的高风险改动，如果有其他模型族可用，优先请**另一个模型族**的 T1 模型审查（写代码的模型族和审查的模型族不同）。两方结论冲突时，交给用户决定，并把冲突记入 open-questions。

**共同底线**：不同模型对文字规则的理解可能不同，因此以机器检查为准：`make verify`、提交钩子、CI。文字规则是第二道防线。

## 4. 接入一个新的 harness

只在真的开始使用某个 harness 时才做，不预先建空文件：

1. 确认它能读到 `AGENTS.md`。读不到的，加一个只含指向说明的入口文件，例如 Gemini CLI 用 `GEMINI.md`，内容为“遵循 AGENTS.md 与 docs/agents/README.md”。
2. 在 §3 的表里补一列对应模型；如果该 harness 支持角色或指令定义，可以像 `.claude/` 一样做薄适配层，内容指向本目录。
3. 确认该 harness 的提交方式不会自动加署名（例如关闭“co-author”类选项）。提交钩子和 CI 会拦截署名，但最好从源头关掉。
4. 在 `docs/handover/worklog.md` 记一行“接入 <harness>”。
