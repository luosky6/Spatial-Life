# 主会话交接卡

> 状态：滚动更新 · 更新：2026-12-17 · 关联：全部 · 用法见 [agent-collaboration.md](../architecture/agent-collaboration.md) §7

换主会话时从这里接手：旧会话运行 `/handoff` 更新本卡，新会话运行 `/takeover` 读取本卡。这里只放不属于任何切片的事项，处理完的条目直接删除。

## 当前进度

- 仓库骨架已建立并推送到 origin/main（首个提交 01fc609）：规格 V1.1、M0 计划、协作与文档规范、core 模块骨架、分层配置与 schema。
- 协作规范已支持跨 harness：会话开工先 `python3 scripts/coord.py register`，查看状态用 `make coord`。
- M1 切片路线草稿已写入 [slices/README.md](../slices/README.md)（S01～S14，含分层记忆 S14；M2 / M3 已补入空间 MCP、手-物交互、局部几何重建）。
- 下一步（两条线并行）：用户做 M0 真机验证，从 SP00 开始（[m0-plan.md](../spikes/m0-plan.md)）；Agent 做不需要头显的切片，从 S01 开始。

## 运行中的会话与资源占用

- 无。

## 等用户决定

- 见 [open-questions.md](../quality/open-questions.md)。
