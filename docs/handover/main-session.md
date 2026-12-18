# 主会话交接卡

> 状态：滚动更新 · 更新：2026-12-18 · 关联：全部 · 用法见 [agent-collaboration.md](../architecture/agent-collaboration.md) §7

换主会话时从这里接手：旧会话运行 `/handoff` 更新本卡，新会话运行 `/takeover` 读取本卡。这里只放不属于任何切片的事项，处理完的条目直接删除。用户偏好与协调方式见 [user-preferences.md](user-preferences.md)。

## 当前进度

- **2026-12-18 起全部在 Windows 上开发**，Linux 端停用；环境与接手步骤见 [windows-setup.md](windows-setup.md)。脚本、提交钩子、Makefile 已兼容 Windows（Git Bash）。
- 规格 V1.1、M0 计划、协作与文档规范、core 模块骨架、分层配置与 schema 已在 `main` 上；路线见 [slices/README.md](../slices/README.md)（M1 为 S01～S14），V2 候选方向见规格 §20.2。
- **SP00**：操作单 DT-001（已改为 Windows 版）、真机验证单 DT-002、3 个实验脚本（从未编译过）已合并。下一步由用户执行 DT-001 → DT-002（[device-tests.md](device-tests.md)）。
- **S01 已实现并合并**（2026-12-18）：17 条 AC 全部通过，Opus 审查的问题已修复；SQLite 与 JSON 库的决定见 ADR-0004。Quest 上的运行由 SP10 验证（Q-005，运行说明见 [sp10-handoff.md](../slices/S01-event-store/sp10-handoff.md)）。**交给 S02 的事项**：打开存档后用 `IStorage.MaxHlc` Seed HLC（见 S01 `tasks.md` 状态卡“交给后续切片”）。
- Agent 线的下一步：派 S02（运行时与配置），之后 S05、S11 并行。
- Windows 上新开会话前，Claude Desktop 可能要求先信任仓库（在被启动的会话里点 Trust repository）。

## 运行中的会话与资源占用

- 无。Linux 端会话已全部结束，worktree 已清理；所有工作都在 GitHub 的 `main` 上。

## 等用户决定

- 见 [open-questions.md](../quality/open-questions.md)（Q-003 YamlDotNet、Q-004 配置默认值、Q-005 SQLite/JSON 库在 Quest 上的验证）。
