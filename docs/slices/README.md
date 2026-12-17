# 切片

每个可交付的需求是一个切片，目录为 `docs/slices/SNN-<简称>/`，里面包含 `spec.md`、`plan.md`、`tasks.md`（模板见 [templates/](../templates/)）。

- 编号全局递增（S01、S02 …），不按里程碑重新编号；撤销的切片保留编号。
- spec 冻结之后才能开始实现；`tasks.md` 顶部的状态卡是跨会话交接的唯一入口。
- 流程见 [agent-collaboration.md](../architecture/agent-collaboration.md) §4。

| 切片 | 里程碑 | 名称 | 状态 |
|---|---|---|---|
| — | M1 | 在 M0 结束后，根据实测结果拆分 | — |
