# Git 规范

> 状态：生效 · 更新：2026-12-17 · 关联：AGENTS.md 规则 10 · 检查：`.githooks/commit-msg`、CI

## 1. 远程与分支

- 远程仓库：`origin` = https://github.com/luosky6/Spatial-Life.git
- `main` 必须始终保持 `make verify` 通过。
- 工作分支命名：
  - 切片：`s<NN>-<简称>`，例如 `s03-event-log`
  - 验证项：`sp<NN>-<简称>`
  - 文档：`doc-<简称>`
- 并行会话各用一个 worktree 和一个分支，由主会话合并回 `main`，合并后运行全量检查。
- 推送需经用户同意；不改写已推送的历史，不强推 `main`。

## 2. 提交信息

```
<ID>: <英文祈使句，说明做了什么>

<可选正文：为什么这样做、关联的 AC 或 DT>
```

| ID 前缀 | 用于 |
|---|---|
| `S01` / `SP03` / `ADR-0002` | 对应的切片、验证项、ADR |
| `DOC` | 只改文档 |
| `PLT` | 构建、CI、脚本、仓库基础设施 |
| `CFG` | 只改配置默认值 |
| `FIX` | 不属于任何切片的修复 |

示例：`S03: add append-only event log with HLC ordering`

## 3. 署名（硬性规则）

- **任何 Agent 提交时都不把自己加为作者、提交者或共同作者。** 不加 `Co-Authored-By: <Agent>` 行，也不加 “Generated with …” 之类的标记。
- 作者和提交者都使用用户本人的 git 身份。Agent 不修改 `user.name` 和 `user.email`。
- 本地由 `.githooks/commit-msg` 检查（`make setup` 会启用钩子；`.githooks/` 中另有 git-lfs 生成的 4 个钩子，不要删除），CI 会对 PR 中的每个提交再检查一遍。
- 不用 `--no-verify` 绕过钩子。

## 3.1 执行记录（硬性规则）

改动 `docs/` 以外文件的提交，必须在同一提交里新增一行执行记录，写明 harness 和模型。按标题前缀决定位置：`SNN` 记在切片 tasks.md，`SPNN` 记在结果文档或 worklog，其余记在 `docs/handover/worklog.md`。由 `scripts/check_records.py` 在 commit-msg 钩子和 CI 中拦截（[agent-collaboration.md](../architecture/agent-collaboration.md) §6）。

## 4. 不提交的内容

由 `.gitignore` 保证：

- `assets-local/`、`config/local/`、`recordings/`、`.env*`
- 构建产物：`core/artifacts/`、Unity 的 `Library/`、`Temp/`、`Builds/`
- 大体积的二进制资产（Unity 资源）走 Git LFS（见 `.gitattributes`）；提交前确认已安装 `git-lfs`。
