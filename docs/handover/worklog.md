# 工作记录（切片以外的改动）

> 状态：滚动更新 · 更新：2026-12-17 · 关联：PLT、FIX、CFG、DOC、ADR 及未建结果文档的 SP 改动 · 规则见 [agent-collaboration.md](../architecture/agent-collaboration.md) §6

切片内的改动记在该切片 `tasks.md` 的“执行记录”里，这里只记不属于任何切片的改动。每个改动非 `docs/` 文件的提交都必须在本表（或对应切片 / 验证结果）**新增一行**，否则提交钩子和 CI 会拦截（`scripts/check_records.py`）。提交号在提交前未知时写“本提交”。只追加，不修改历史行。

| 时间 | ID | 内容 | 角色 | harness | 模型 | 提交 | 备注 |
|---|---|---|---|---|---|---|---|
| 2026-12-17 | PLT | 仓库骨架：规格 V1.1、M0 计划、协作与文档规范、core 骨架、分层配置与 schema | 主 Agent | claude-code | claude-opus-5-5 | 01fc609 | 补记 |
| 2026-12-17 | PLT | 提交 git-lfs 钩子，`make setup` 启用 LFS | 主 Agent | claude-code | claude-opus-5-5 | b35e158 | 补记 |
| 2026-12-17 | PLT | 跨 harness 协作：md 协调通道 `coord.py`、留档拦截 `check_records.py`、角色与流程迁到 `docs/agents/`、模型能力分档 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户决定：跨 harness 用 md 通信、记录 harness 与模型、拦截 |
| 2026-12-17 | DOC | M1 切片路线草稿 S01～S13、M2～M4 粗拆；SP10 的核心库工作并入 S01 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户同意写入文档 |
| 2026-12-17 | DOC | 补充路线：S14 分层记忆（M1）、空间 MCP Server 与 Skill、手-物交互（M2）、局部几何重建（M3）；规格新增 FR-16、FR-17、§7.4，§19 第 21 条 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户同意按建议补进路线 |
| 2026-12-17 | DOC | 规格新增 §20.2 V2 候选方向：主线“长期第一人称空间记忆”，V2-01～V2-07；§19 第 22 条；明确不做仿真机器人 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户同意写入规格 |
| 2026-12-17 | SP00 | 安装与建工程操作单 DT-001、真机验证单 DT-002、SP00 实验脚本（未在 Unity 中验证）、THIRD_PARTY 待引入清单 | unity-dev | claude-code | claude-sonnet-5-5 | 本提交 | 待用户：批准依赖、执行 DT；Linux 开发机无官方支持声明 |
| 2026-12-17 | DOC | 验收并合并 SP00（DT-001、DT-002、实验脚本）与 S01 草稿；S01 规格冻结（Q1～Q8 按推荐），新增 Q-005；DT-001 改为依赖已批准 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户：全部按推荐 |
| 2026-12-18 | PLT | 迁移到 Windows 开发：脚本与提交钩子兼容 Windows（coord.py 文件锁、UTF-8 输出、Python 探测），文档检查跳过会话 worktree；新增用户偏好与 Windows 环境指南，CLAUDE.md 自动加载偏好；DT-001 改为 Windows 版；更新交接卡 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户：全部转到 Windows 开发 |
| 2026-12-18 | DOC | 验收并合并 S01 实现（AC-01～AC-17，Opus 审查 3 必须修 + 8 建议修已修复）；spec 补“内容相同”澄清，状态改为已实现；新增 ADR-0004（SQLitePCLRaw、Newtonsoft.Json） | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户：修好后移交 Windows |
| 2026-12-18 | DOC | 完善 Windows 交接：windows-setup 增加最快路径、接手提示词、工作逻辑与流程核对清单、踩坑清单；新增 dispatch 流程（派发、验收、合并、推送、清理）与 /dispatch 指令；takeover 读取用户偏好 | 主 Agent | claude-code | claude-opus-5-5 | 本提交 | 用户：直接用 windows-setup 交接 |
| 2026-12-18 | DOC | 双机分工与按工作项交接：新增 machines.md（机器分工、当前协调者、跨机器资源占用）；交接卡加“进行中的工作项”表；handoff / takeover / dispatch / slice、agent-collaboration §3.2 §3.6 §7、用户偏好（工作分支可直接推送）、windows-setup §5.1 台式机接入；handoff 增加“上下文落盘”（决定、偏好、本地记忆、隐性上下文、等用户的事），交接卡加“接手须知”“等用户做的事”，machines.md 加环境状态；Unity 编辑器改到台式机安装；修正 S01 状态卡过时描述 | nb-main | claude-code | claude-opus-5-5 | 本提交 | 用户：双机方案全部按推荐；handoff 尽量落盘记忆；Unity 去台式机装 |
| 2026-12-22 | DOC | 协调者换到笔记本的 Linux 系统；审核 S02 的 T01（一处注释需改）、T02；更新机器分工与交接卡 | 主 Agent | claude-code | claude-opus-5-6 | 本提交 | 用户：协调者换到 Linux，开始做 S02 |
