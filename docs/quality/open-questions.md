# 待决问题

> 状态：滚动更新 · 更新：2026-12-18 · 关联：全部 · 用法见 [documentation.md](../conventions/documentation.md) §6

需要用户决定、或者暂时按默认值处理的事项。用户决定后，把结论写回对应文档，并从本表删除该条目；编号不复用，下一条从 Q-006 开始。

2026-12-17 用户决定 Q-001：提交使用 gh 绑定的身份 `luosky6 <166305797+luosky6@users.noreply.github.com>`（仓库级 git 配置），已从本表删除。同日 Q-002：已安装 .NET SDK 10.0.114 与 git-lfs 3.8.1，`make core-test` 首次通过（21 项）。

| # | 来源 | 问题 | 当前默认 / 建议 | 决定后改哪里 |
|---|---|---|---|---|
| Q-003 | ADR-0002 | 配置在 Unity 运行时的解析库 | YamlDotNet（MIT），已由 S02-Q2 批准（2026-12-18），只用节点树（表示模型），不用反射反序列化；IL2CPP 兼容性仍等 SP10 验证 | ADR-0002、THIRD_PARTY.md |
| Q-004 | config/defaults | 各配置项的默认值均为初稿（检测频率、门控阈值、预算等） | 按 M0 实测结果修订；S02-Q12 新增的 `runtime.secrets.store`、`runtime.event_bus.max_events_per_pump`、`runtime.scheduler.main_lane_budget_ms`、`runtime.shutdown_timeout_ms` 也是初稿值 | `config/defaults/` |
| Q-005 | S01 spec §9 | SQLitePCLRaw（含 e_sqlite3 原生库）与 Newtonsoft.Json 能否在 Quest IL2CPP 上正常加载与运行 | 已批准采用；SP10 实测，失败时换 Microsoft.Data.Sqlite 或 Unity 侧原生库 | S01 plan §2.3、THIRD_PARTY.md |
