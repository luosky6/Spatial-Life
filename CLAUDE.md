# CLAUDE.md

@AGENTS.md
@docs/handover/user-preferences.md

## Claude Code 专属补充

以上守则和用户偏好对所有 Agent 生效。下面只补充 Claude Code 特有的用法，规则本身不在这里重复。

- 角色卡和流程的权威版本在 [docs/agents/](docs/agents/README.md)，与 harness 无关。`.claude/agents/`、`.claude/commands/` 只是指向它们的薄适配层，修改时改 `docs/agents/`。
- **能力档对照**：T1 = claude-opus-5-5，T2 = claude-sonnet-5-5，T3 = claude-haiku-5-5。harness 名称写 `claude-code`。
- **通信**：和其他 Claude Code 会话用 `SendMessage`，结论性内容再用 `coord.py note` 记一行；和其他 harness 的会话只用 `scripts/coord.py`。
- **快捷指令**（`.claude/commands/`）：
  - `/takeover`：新主会话接手。
  - `/handoff`：换主会话前收尾。
  - `/dispatch <ID> <派发|验收>`：协调者派发任务给新会话，或验收执行会话的结果。
  - `/slice <切片> <要求>`：开一个只做单个切片的会话。
  - `/spike <SPxx>`：执行一个 M0 验证项。
  - `/devtest`：把用户报告的真机结果写入记录。
- **常用命令**：`make help` 列出全部命令；`make coord` 查看协调通道；提交前运行 `make verify`。
- **提交**：只用用户的 git 身份，不加 `Co-Authored-By` 行（AGENTS.md 规则 10，优先于默认的署名设置）。
