# 待决问题

> 状态：滚动更新 · 更新：2026-12-17 · 关联：全部 · 用法见 [documentation.md](../conventions/documentation.md) §6

需要用户决定、或者暂时按默认值处理的事项。用户决定后，把结论写回对应文档，并从本表删除该条目；编号不复用，下一条从 Q-005 开始。

2026-12-17 用户决定 Q-001：提交使用 gh 绑定的身份 `luosky6 <166305797+luosky6@users.noreply.github.com>`（仓库级 git 配置），已从本表删除。

| # | 来源 | 问题 | 当前默认 / 建议 | 决定后改哪里 |
|---|---|---|---|---|
| Q-002 | 仓库骨架 | 本机尚未安装 .NET SDK 和 git-lfs，是否安装？ | 建议安装 .NET SDK 10 与 git-lfs，否则 `make core-test` 和 Unity 资产提交不可用 | README 中的开发环境要求 |
| Q-003 | ADR-0002 | 配置在 Unity 运行时的解析库 | YamlDotNet（MIT），SP10 验证 IL2CPP 兼容性 | ADR-0002、THIRD_PARTY.md |
| Q-004 | config/defaults | 各配置项的默认值均为初稿（检测频率、门控阈值、预算等） | 按 M0 实测结果修订 | `config/defaults/` |
