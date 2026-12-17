# CLAUDE.md

@AGENTS.md

## Claude Code 专属补充

以上守则对所有 Agent 生效。下面只补充 Claude Code 特有的用法，规则本身不在这里重复。

- **主会话负责协调和验收**，按职责派 subagent（定义在 `.claude/agents/`）。任务单与回执的格式、模型选择规则、切片流程见 [agent-collaboration.md](docs/architecture/agent-collaboration.md)。小改动由主会话直接做。
- **快捷指令**（`.claude/commands/`）：
  - `/takeover`：新主会话接手。
  - `/handoff`：换主会话前收尾。
  - `/slice <切片> <要求>`：开一个只做单个切片的会话。
  - `/spike <SPxx>`：执行一个 M0 验证项。
  - `/devtest`：把用户报告的真机结果写入记录。
- **常用命令**：`make help` 列出全部命令；提交前运行 `make verify`。
- **提交**：只用用户的 git 身份，不加 `Co-Authored-By` 行（AGENTS.md 规则 10，优先于默认的署名设置）。
