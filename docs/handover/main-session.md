# 主会话交接卡

> 状态：滚动更新 · 更新：2026-12-22 · 关联：全部 · 用法见 [agent-collaboration.md](../architecture/agent-collaboration.md) §7

换主会话时从这里接手：旧会话运行 `/handoff` 更新本卡，新会话运行 `/takeover` 读取本卡。这里只放不属于任何切片的事项，处理完的条目直接删除。用户偏好见 [user-preferences.md](user-preferences.md)，机器分工与当前协调者见 [machines.md](machines.md)。

## 进行中的工作项

每行一个需求（切片、验证项、DT 或文档任务），接手时逐行核对：分支在 `origin` 上存在、最新提交一致。“已推送”为“否”的行必须写明只在哪台机器本地。完成并合并后删除该行。

| ID | 状态 | 执行会话 | 机器 | 分支 | 最新提交 | 已推送 | 下一步 |
|---|---|---|---|---|---|---|---|
| DT-001 | 待用户执行 | 用户 | `pc`（Unity 在台式机） | — | — | — | 台式机按 windows-setup.md 初始化后执行 DT-001 → DT-002 |
| S02 | T01、T02 已审核（T01 改一处注释）；T03～T07 实现中，之后 T08～T11 | `s02-impl-a` | `nb`（Linux） | 待执行会话回报；T01、T02 在 `claude/s02-t01-contracts-fe4681`、`claude/s02-t02-config-1436ec` | 5ab300a、bbc6131 | T01、T02 是 | 验收 T03～T07（密钥部分加 Opus 审查），再派 T08 |

## 接手须知

- 笔记本 `nb` 只做不需要独显的轻量任务；**Unity 编辑器装在台式机上，笔记本不装**（用户 2026-12-18）。笔记本可用内存约 12.8 GB，执行会话同时最多 1～2 个。
- Unity Hub 已自动升级到 4.x（MSIX 包），不再支持 `-- --headless` 命令；命令行安装和构建要用独立的 Unity CLI（`unity install` 等）。

## 当前进度

- **2026-12-22 起笔记本暂时改用 Linux**，先做不需要 Unity 和头显的切片（S02 → S11、S05 → S14，以及 S08、S12 的核心部分），做完一起交接回 Windows；**双机**：笔记本做 core / 文档 / 协调，台式机做 Unity 与真机（[machines.md](machines.md)）。当前协调者 `nb-main`。
- 规格 V1.1、M0 计划、协作与文档规范、core 模块骨架、分层配置与 schema 已在 `main` 上；路线见 [slices/README.md](../slices/README.md)（M1 为 S01～S14）。
- **SP00**：DT-001（Windows 版）、DT-002、3 个实验脚本（从未编译过）已合并，等用户在台式机上执行。
- **S01 已实现并合并**：交给 S02 的事项见 S01 `tasks.md` 状态卡“交给后续切片”（打开存档后用 `IStorage.MaxHlc` Seed HLC）。
- **S02 规格已冻结**（2026-12-18，spec §9 全部按推荐）：范围包含配置、密钥、组装、事件总线、调度器、定时快照、日志。Agent 线：S02 实现（T01 起），之后 S05、S11 并行。

## 运行中的会话与资源占用

- `nb-main`（协调者，笔记本）。跨机器资源占用见 [machines.md](machines.md) §3。

## 等用户决定

- 见 [open-questions.md](../quality/open-questions.md)（Q-003 YamlDotNet、Q-004 配置默认值、Q-005 SQLite/JSON 库在 Quest 上的验证）。

## 等用户做的事

- `nb`：第一次运行 `winget` 时接受源协议；Quest Link 安装器已经打开（核显大概率用不了 Link，可以装也可以取消）。
- `pc`：按 [windows-setup.md](windows-setup.md) §1～§3 初始化，再用 §5.1 的提示词接入；在 Unity Hub 里安装 Unity 6000.3.31f1 和 Android 模块（Android Build Support、SDK & NDK Tools、OpenJDK），装 Quest Link 和 Meta Quest Developer Hub；登记 [machines.md](machines.md) §1 的配置；之后执行 DT-001。
