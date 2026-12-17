# 文档规范

> 状态：生效 · 更新：2026-12-17 · 关联：全部文档 · 检查：`make lint-docs`（`scripts/check_docs.py`）

## 1. 原则

1. **一个事实只写在一处。** 其他地方只放链接。规格只写摘要和决策；细节分别放进切片、ADR、架构文档。
2. **文档按需创建。** 不预建空文件；目录的用途写在它的 `README.md` 里。
3. **为接手者而写。** 一个没读过对话记录的 Agent，只看文件就能继续工作。
4. **写结论，不写过程。** 讨论过程留在对话里，文件里只写结果、理由和出处。

## 2. 文档类型与位置

| 类型 | 位置 | 用途 | 更新方式 |
|---|---|---|---|
| 总体规格 | `docs/PROJECT_SPEC.md` | 范围、架构基线、决策记录（§19） | 经用户同意后修改，并在 §19 和 CHANGELOG 登记 |
| 架构文档 | `docs/architecture/*.md` | 模块、配置、协作等横向设计 | 随设计演进更新 |
| ADR | `docs/architecture/adr/NNNN-<主题>.md` | 一项技术选型及其理由 | 已接受的 ADR 不修改，用新 ADR 取代 |
| 规范 | `docs/conventions/*.md` | 文档、代码、Git 规范 | 经用户同意后修改 |
| 领域文档 | `docs/domain/*.md` | 术语表、状态机、行为规则 | 同上 |
| 切片 | `docs/slices/<切片>/{spec,plan,tasks}.md` | 一个可交付需求的规格、方案和任务 | 规格冻结后只改 tasks |
| 验证计划与结果 | `docs/spikes/` | M0 等阶段的验证计划和实测结果 | 结果文档一经确认不改，复测时新建一份 |
| 交接 | `docs/handover/*.md` | 主会话交接卡、设备验证队列 | 滚动更新，处理完的条目直接删除 |
| 质量 | `docs/quality/*.md` | 待决问题、验收记录 | 滚动更新 |
| 模板 | `docs/templates/*.md` | 新建文档时复制使用 | 经用户同意后修改 |
| 归档 | `docs/archive/` | 被取代的旧版本 | 只读 |

## 3. 头部格式（必需）

除 `README.md`、模板和归档外，`docs/` 下的每篇文档都以标题加一行头部开始：

```markdown
# 标题

> 状态：<状态> · 更新：YYYY-MM-DD · 关联：<ID 列表> · SPEC §<节号>
```

| 状态 | 含义 |
|---|---|
| 草稿 | 正在写，不能作为实现依据 |
| 讨论中 | 等用户决定 |
| 已冻结 | 可以作为实现依据；修改需要用户同意 |
| 生效 | 规范类文档正在使用 |
| 已实现 | 切片已完成 |
| 已取代 | 被某份文档取代，头部写明指向 |

修改正文时，必须同时更新“更新”日期。

## 4. 编号

| 前缀 | 对象 | 示例 | 定义位置 |
|---|---|---|---|
| `FR-NN` | 产品需求 | FR-07 | 规格 §2.1 |
| `D-NN` | 总体决策 | D-14 | 规格 §19（表中“编号”列） |
| `M0`~`M4` | 里程碑 | M1 | 规格 §20.1 |
| `SPNN` | 验证项（spike） | SP03 | `docs/spikes/m0-plan.md` |
| `SNN` | 切片，全局递增，不按里程碑重新编号 | S01 | `docs/slices/README.md` |
| `SNN-AC-NN` | 验收用例 | S01-AC-03 | 切片 spec §8 |
| `SNN-TNN` | 切片任务 | S01-T04 | 切片 tasks |
| `ADR-NNNN` | 技术决策 | ADR-0002 | `docs/architecture/adr/` |
| `Q-NNN` | 待决问题 | Q-004 | `docs/quality/open-questions.md` |
| `DT-NNN` | 设备验证 | DT-012 | `docs/handover/device-tests.md` |

编号一旦分配就不复用；撤销的条目保留编号，并标注“撤销”。

## 5. 语言与格式

- **正文用中文**；代码标识符、文件名、命令、配置键保持英文原样，并用反引号包裹。
- **双语范围**：`README.md` / `README.en.md`、安装与隐私文档提供中英双语，顶部放一行语言切换链接；其他文档中文先行。
- **文件名**：英文 kebab-case，例如 `agent-collaboration.md`；`README.md`、`PROJECT_SPEC.md`、`CHANGELOG.md` 等约定俗成的大写文件名除外。
- **链接**：仓库内一律用相对链接，并通过 `make lint-docs` 检查；引用规格章节时写成 `SPEC §11.2`。
- **图**：使用 mermaid，不提交二进制图片版本；实验截图放在 `docs/spikes/results/assets/`。
- **长度**：状态卡不超过 15 行，交接卡保持一屏以内，任务单中“要读”不超过 5 个文件。
- **数字**：性能数据必须附带测量条件（硬件、版本、样本量、P50/P95）；没有实测的值标为“初稿”或“估算”。

## 6. 变更记录

| 变化 | 记在哪里 |
|---|---|
| 范围或产品决策 | 规格 §19 新增一行 + CHANGELOG |
| 技术选型 | 新 ADR；规格 §9.2 如有涉及，同步更新链接 |
| 可交付的功能变化 | CHANGELOG `[Unreleased]` |
| 切片执行中发现的计划外改动 | 切片 tasks.md 的“计划外改动”一节 |
| 默认值的临时取舍 | open-questions，用户复核后写回对应文档 |

## 7. 模板

新建文档时，从 [templates/](../templates/) 复制对应模板：

- [spec.md](../templates/spec.md)
- [plan.md](../templates/plan.md)
- [tasks.md](../templates/tasks.md)
- [adr.md](../templates/adr.md)
- [spike-result.md](../templates/spike-result.md)
- [device-test.md](../templates/device-test.md)
