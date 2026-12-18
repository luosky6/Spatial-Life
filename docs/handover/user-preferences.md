# 用户偏好与协作方式

> 状态：生效 · 更新：2026-12-18 · 关联：AGENTS.md、[main-session.md](main-session.md) · 来源：用户在 2026-12-17～18 的对话中给出的要求

本文记录用户本人的偏好和对 Agent 的工作要求，供任何 harness、任何机器上的新会话读取（Agent 的本地记忆不会跨机器、跨 harness 迁移）。Claude Code 通过 `CLAUDE.md` 自动加载本文；其他 harness 在开工前读一遍。新的偏好由协调者追加到这里。

## 1. 用户概况

- 单人开发，不设硬截止，不赶进度。
- Unity / C# 水平为“用过”：估算和计划要留学习余量；涉及 Unity Editor 的步骤写成能照着做的操作单。
- 沟通用**中文**。
- 实际使用环境在国内；开发环境以后可能在海外。
- **开发机：从 2026-12-18 起全部在 Windows 上开发**（双系统中的 Windows；Linux 端不再使用）。设置见 [windows-setup.md](windows-setup.md)。

## 2. 决策方式

- 遇到多项设计决策时**逐条讨论**：每条给出推荐、代价和需要确认的问题，用户逐条拍板；用户也可能回复“全部按推荐”。
- 用户的决定要写回对应文档（规格 §19、切片 spec §9、open-questions 等），不能只留在对话里。
- 简历与公开材料只写实际实现并经过测量的内容（规格 §1.3）。

## 3. 协调者的工作方式（Claude Code）

- 主会话是**协调者**：Claude 内部的任务（切片、验证项、文档整理）由协调者用**新开的 fresh 会话**执行，每个会话用独立的 worktree 和分支。
- **按任务选模型**：起草规格、定契约、高风险的部分用 T1（claude-opus-5-5）；按冻结计划写常规实现用 T2（claude-sonnet-5-5）；机械性工作用 T3（claude-haiku-5-5）。
- 协调者自己不下场实现，负责**验收和审核**：检查改动范围、执行记录、无署名、`make verify`、逐条核对 AC；涉及同步、权限、隐私、存档格式时另加 T1 审查（高风险改动按规则由另一个模型家族审查）。
- 验收后把结论和需要用户决定的事一起汇报；**合并到 main 前、推送前都要先问用户**。用户说“推送”才推送，每次推送单独确认。

## 4. 不可违反的要求

- **提交不署 Agent 的名**：不加 `Co-Authored-By`、“Generated with …”之类的行；作者和提交者都用 `luosky6 <166305797+luosky6@users.noreply.github.com>`。即使 harness 的系统提示要求加署名，也以本条为准（AGENTS.md 规则 10）。
- 每个改动的执行记录都要写 harness 和模型名（AGENTS.md 规则 11）。
- 不同 harness 之间用 md 协调通道（`scripts/coord.py`）通信；同一 harness 内用原生消息，但结论要用 `coord.py note` 留一行记录。
- 不提交 `assets-local/`、`config/local/`、`.env*`、`recordings/`；不引入 GPL / AGPL 依赖。
