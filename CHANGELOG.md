# Changelog

本文件记录可交付的变化，格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，版本号遵循语义化版本。

## [Unreleased]

### Added
- S01 事件与存储基础：Abstractions 中的时钟、UUIDv7、HLC、事件信封与存储契约；Infrastructure 中的 SQLite 只追加事件日志、快照、存档版本与迁移、打开时完整性检查（SQLitePCLRaw 2.1.14、Newtonsoft.Json 13.0.3）；Mock 时钟 / ID / 内存存储；信封样例与 `make check-envelopes`；配置项 `runtime.storage.{sqlite_synchronous,busy_timeout_ms,integrity_check_on_open,snapshots_kept}`、`runtime.clock.hlc_max_drift_ms`；强杀测试程序与交给 SP10 的运行说明。
- S01 审查修复：payload 规范化后再存储和判重（`CanonicalJson`）；拒绝打开的存档不留 -wal / -shm；触发器拦截 INSERT OR REPLACE；I/O 错误类型化为 `StorageIOException`；空主文件带 -wal 按损坏拒绝；`IStorage.MaxHlc` 计入快照 HLC；存储选项不再有默认值。
- 跨 harness 协作：md 协调通道（`scripts/coord.py`）、执行记录强制留档（`scripts/check_records.py`，提交钩子与 CI 拦截）、角色卡与流程迁到 `docs/agents/`、模型能力分档与跨模型族审查。
- 仓库骨架：规格 V1.1、M0 验证计划、多 Agent 协作规范、文档/代码/Git 规范、core 模块骨架与架构测试、分层配置与 JSON Schema、默认角色包清单。
