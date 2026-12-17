# ADR-0003 `schema/` 作为跨语言与持久化契约

> 状态：已接受 · 更新：2026-12-17 · 关联：D-14、D-15 · SPEC §3.2、§13

## 背景

C#（core、Unity）、TS（DSH 插件）、Python（sidecar、工具）之间需要交换事件、工具调用和配置；存档会跨版本迁移；多个 Agent 会并行开发两端。

## 决定

- `schema/` 中的 JSON Schema 是跨进程消息、事件信封、配置、内容包的唯一契约。TS 和 Python 的类型从 schema 生成；C# 侧的类型手写，但由测试对照 schema 校验。
- 每个事件都带 `schema_version` 字段，存档的格式变化只能通过新增版本加迁移来完成，不修改已发布的版本。
- 切片流程中“契约先行”：先提交 schema 和 Abstractions 接口，再开始并行的测试与实现（agent-collaboration.md §4）。

## 后果

- schema 的改动需要审批，并由 Opus 级别的 reviewer 审查。
- 需要一个生成和校验工具链（在第一个用到 TS 或 Python 契约的切片中补充）。
