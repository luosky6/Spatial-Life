# 代码规范

> 状态：生效 · 更新：2026-12-17 · 关联：D-14、ADR-0001 · SPEC §3.2

## 1. 通用

- 标识符、注释、日志文本用英文；面向用户的文案经本地化表（后续切片设计）输出，不在代码里写死中文。
- 不写魔法数：阈值、频率、超时、预算都从配置读取（[configuration.md](../architecture/configuration.md)）。
- 外部调用必须可取消、有超时、失败时有显式结果，不默认成功（SPEC §7.3）。
- 格式由 `.editorconfig` 统一：4 空格缩进（YAML、JSON、TS 用 2 空格），LF 换行，UTF-8 编码。

## 2. C#（`core/`、`unity/`）

| 规则 | 说明 |
|---|---|
| **只用 C# 9** | Unity 6 只支持到 C# 9：不用 file-scoped namespace、`record struct`、`global using`、`required` 等更新的语法。`Directory.Build.props` 已锁定 `LangVersion` |
| 目标框架 | `core/src` 统一 `netstandard2.1`；测试项目用 `net10.0` |
| 命名空间 | 与程序集同名：`SpatialLife.<Module>[.<Sub>]` |
| 可空 | `Nullable=enable`；警告视为错误 |
| 时间与 ID | 只通过 `IClock`、`IIdGenerator`（Abstractions）获取，不直接调用 `DateTime.Now` 或 `Guid.NewGuid` |
| 异步 | 公开的异步方法必须接收 `CancellationToken`；`core` 内部不用 `async void` |
| 状态 | 不用可变的静态字段；依赖通过构造函数注入，由 `SpatialLife.Runtime` 组装 |
| 反射与 IL2CPP | 避免运行时反射和动态代码生成；必须用到时，在 `unity/` 的 `link.xml` 中保留类型并写明原因 |
| Unity 侧 | MonoBehaviour 只做桥接：读取设备、调用 core、渲染结果；不在 `Update()` 里等待网络 |
| 测试 | xUnit；测试名或特性里标注 AC 编号，例如 `// S03-AC-02` |

## 3. TypeScript（`bridge-dsh/`，M4 起）

- 开启 `strict` 模式；类型由 `schema/` 生成，不手写契约类型。
- 不持有业务状态，只做协议转换和转发。

## 4. Python（`sidecar/`、`tools/`、`scripts/`）

- Python ≥ 3.11，用 uv 管理依赖；单文件脚本用 PEP 723 内联声明依赖。
- 用 ruff 做格式化和检查（引入 sidecar 时配置）。
- 模型推理优先使用 ONNX Runtime；PyTorch 只在必要时用，并且放在可选增强包里。

## 5. 依赖

新增依赖属于“要先问”的事项（AGENTS.md §1.2）。批准后：

1. 在 `THIRD_PARTY.md` 登记名称、版本、许可证、用途、是否随包分发；
2. C# 依赖写进 `core/Directory.Packages.props` 统一管理版本；
3. 禁止 GPL / AGPL 依赖；模型权重的许可证单独核查。
