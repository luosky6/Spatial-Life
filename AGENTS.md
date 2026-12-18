# AGENTS.md — 协作守则（所有 Agent 与人）

> 状态：生效 · 更新：2026-12-18 · 适用：参与本仓库的所有编码 Agent（Claude、Codex、Cursor、Copilot 等）和人

本文件是仓库协作规则的**唯一权威出处**，与 harness 无关：Claude Code、Codex、Cursor、Copilot、Gemini CLI 等都遵守同一套。`CLAUDE.md` 通过引用本文件加载它，`CONTRIBUTING.md` 只放入口链接。**开工前先读 [docs/agents/README.md](docs/agents/README.md)**：如何登记会话、角色卡、流程、能力档。细节规范在下文链接的文档里；如果本文件与链接文档不一致，以链接文档为准，并修正本文件。

SpatialLife 是一个开源的空间智能体运行框架：在 Meta Quest 3 的 MR 环境中运行持续存在的数字角色，PC 端可选增强。总体规格见 [docs/PROJECT_SPEC.md](docs/PROJECT_SPEC.md)，当前阶段为 **M0 技术验证**（[m0-plan](docs/spikes/m0-plan.md)）。

**你的角色是协作者，不是架构师。** 在既有约定内完成被指派的那一件事；拿不准时停下来问，不要猜。

---

## 0. 硬性规则（违反任何一条，改动都会被退回）

1. **不做没被要求的改动。** 不顺手重构、改格式、升级依赖或重命名；看起来没用的代码和文档也不删。
2. **产品决策不自己定。** 规格没写、或与规格冲突的事项，停下来问用户；暂时按默认值实现的，登记到 [open-questions.md](docs/quality/open-questions.md)，并做成可配置项。
3. **`core/` 不依赖 Unity。** 不写 `using UnityEngine`，不引用 Unity 包；模块之间的引用只能按 [module-dependencies.json](core/module-dependencies.json) 来（[modules.md](docs/architecture/modules.md)）。
4. **业务逻辑只放在 `core/`。** `unity/` 只负责表现层和设备层；`bridge-dsh/`、`sidecar/` 不持有状态。
5. **外部能力一律通过 Provider 接口调用**，包括模型、ASR/TTS、相机、锚点、存储，并且每个接口都要有 Mock 实现。引擎代码不直接调用 SDK 或 HTTP。
6. **可调参数一律放进配置。** 阈值、频率、预算、端点都写进 `config/` 和对应的 `schema/`，不在代码里写死（[configuration.md](docs/architecture/configuration.md)）。
7. **数据来源不混写。** 事件和记录都带信封字段（ID、HLC、来源、状态域）；观测、推断、模拟分开标记；角色只能修改虚拟资产，不能改写真实世界状态。
8. **密钥和隐私数据不外泄。** API Key 只能用 `secret://` 引用，不进仓库、日志或同步内容；默认不保存原始视频和音频；图片上传必须先经过授权。
9. **许可证要干净。** 不引入 GPL/AGPL 依赖（包括 Ultralytics YOLO 的代码和权重）；新依赖先登记到 [THIRD_PARTY.md](THIRD_PARTY.md)；不提交 `assets-local/` 和未获授权的角色资产。
10. **提交不署 Agent 的名。** 不加 `Co-Authored-By: <Agent>`、“Generated with …”之类的行；作者和提交者都用用户本人的 git 身份。由 `.githooks/commit-msg` 和 CI 检查。
11. **每个改动都要留档。** 改动 `docs/` 以外文件的提交，必须在同一提交里新增一行执行记录，写明 harness 和模型（[agent-collaboration.md](docs/architecture/agent-collaboration.md) §6）。由提交钩子和 CI 拦截检查。
12. **跨 harness 只通过 md 协调通道通信**（`scripts/coord.py`）；同 harness 可以用原生消息，但结论性内容要用 `coord.py note` 记一行。
13. **真机结论要有实测记录。** 性能、精度、延迟的结论必须附带实验记录（[spikes](docs/spikes/)）；不能用模拟或 Editor 结果代替真机。

## 1. 改动边界

### 1.1 可以直接改（限于被指派任务的范围）

- 任务单“可改”一栏列出的文件；
- 当前切片的代码与测试，以及本切片的 `tasks.md` 勾选和状态卡；
- 本任务直接涉及的文档条目（CHANGELOG、术语表新增词条）。

### 1.2 要先问（说明理由，得到用户或主 Agent 同意后再动）

| 对象 | 原因 |
|---|---|
| `docs/PROJECT_SPEC.md`、ADR、`docs/domain/` | 规格和技术决策的权威来源，只记录用户的决定 |
| `core/module-dependencies.json`、`core/src/SpatialLife.Abstractions/` | 模块边界与公共契约，改动会波及所有模块 |
| `schema/` | 跨语言契约（C# / TS / Python）以及存档格式 |
| `config/defaults/` 中的默认值、`permissions.yaml`、`privacy.yaml` | 涉及行为、权限和隐私的默认值 |
| 新增或升级依赖（csproj、`Directory.Packages.props`、`package.json`、`pyproject.toml`、Unity manifest） | 属于技术选型，涉及许可证 |
| `Makefile`、`.github/`、`.githooks/`、`scripts/` | 构建与质量门禁 |
| 删除文件或功能，修改公开接口 | 需要确认没有调用方依赖 |

### 1.3 不能碰

- `assets-local/`、`config/local/`、`.env*`、`recordings/`，以及仓库以外的任何文件；
- 已发布的存档迁移和 schema 版本（出了问题就新增版本，不改旧版本）；
- 跳过钩子提交（`--no-verify`），或修改 git 用户配置；
- 修改执行记录、worklog、通信归档中已有的行（只能追加）。

## 2. 开工前阅读顺序（只读当前任务需要的部分）

1. 本文件（Claude 会自动加载）。
2. [用户偏好与协作方式](docs/handover/user-preferences.md)：用户的沟通、决策和验收要求（Claude 会自动加载）。
3. [docs/agents/README.md](docs/agents/README.md)：用 `python3 scripts/coord.py register` 登记会话，并读自己的 `inbox`。
4. 当前切片的 `docs/slices/<切片>/tasks.md` **状态卡**，再看同目录的 `spec.md`；做验证项时读 `docs/spikes/m0-plan.md` 里对应的一节。
5. 任务单点名的规格章节、ADR、架构文档。**不要通读 `docs/`。**
6. 命名以 [术语表](docs/domain/glossary.md) 为准。

## 3. 规范索引

| 主题 | 文档 |
|---|---|
| 多 Agent 协作：角色、任务单、回执、通信、留档、交接 | [agent-collaboration.md](docs/architecture/agent-collaboration.md) |
| 接入指南、角色卡、流程、能力档（任何 harness） | [docs/agents/](docs/agents/README.md) |
| 文档：类型、头部格式、编号、模板 | [documentation.md](docs/conventions/documentation.md) |
| 代码风格：C# / TS / Python | [coding.md](docs/conventions/coding.md) |
| Git：分支、提交信息、worktree、钩子 | [git.md](docs/conventions/git.md) |
| 模块与依赖方向 | [modules.md](docs/architecture/modules.md) |
| 配置分层与密钥 | [configuration.md](docs/architecture/configuration.md) |
| 技术决策 | [adr/](docs/architecture/adr/) |

## 4. 完成定义（DoD）

- [ ] 符合 spec，每条验收用例（AC）都有测试覆盖并通过；需要真机的 AC 已有设备验证记录
- [ ] `make verify` 通过（文档、配置、提交信息、core 构建与测试）
- [ ] 没有越过模块边界，没有新增写死的参数，新依赖已登记许可证
- [ ] 受影响的文档已更新，`tasks.md` 已勾选、状态卡已更新，CHANGELOG 已记录
- [ ] 每个改动都有执行记录行，写明 harness 和模型
- [ ] 提交信息引用了 ID，并且没有 Agent 署名

## 5. 遇到这些情况，先停下来问

- 规格没覆盖，或者实现会改变用户可感知的行为、隐私或权限；
- 需要改 §1.2 列出的任何对象；
- 真机验证结果与预期不符，需要选择降级方案；
- 同一个问题尝试两次仍未解决。
