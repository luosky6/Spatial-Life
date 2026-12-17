# ADR-0002 配置格式：分层 YAML + JSON Schema

> 状态：已接受（待 SP10 确认 YamlDotNet 在 IL2CPP 上可用） · 更新：2026-12-17 · 关联：FR-12 · SPEC §3.1

## 背景

配置需要人类可读、能写注释（人格设定里有多行文本），能在 CI 和启动时严格校验，并且能在 C#、Python、TS 之间共享。

## 决定

- 人工编辑的文件（配置、人格、内容包）使用 YAML。C# 端用 YamlDotNet 解析，Python 端用 PyYAML。
- 校验使用 JSON Schema 2020-12，统一放在 `schema/`；CI 和运行时加载器使用同一份 schema。
- 分层方式为 defaults → profile → local → 运行时设置（见 [configuration.md](../configuration.md)）。
- 枚举值避免使用 YAML 1.1 会解析成布尔值的词（`on`、`off`、`yes`、`no`）。搭建骨架时已实际踩到 `off` 被读成 `false`，因此用 `disabled` 代替。

## 备选方案

| 方案 | 不选的原因 |
|---|---|
| 纯 JSON | 不能写注释，多行文本难以编辑 |
| JSONC / JSON5 | 不同语言的工具支持参差不齐 |
| TOML | 嵌套层级深时可读性差，Unity 生态支持少 |

## 后果

- YamlDotNet 需要登记许可证（MIT），并在 IL2CPP 下配置 `link.xml` 或使用静态上下文。
- schema 的改动属于契约变更，需要先问（AGENTS.md §1.2）。
