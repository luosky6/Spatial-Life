# ADR-0001 核心库双构建：csproj + asmdef

> 状态：已接受（待 SP10 真机确认） · 更新：2026-12-17 · 关联：D-14 · SPEC §3.2

## 背景

核心逻辑要在 Quest（Unity + IL2CPP）和 PC 上共用（D-14），同时希望脱离 Unity 跑单元测试、做 CI 检查。

## 决定

- `core/src/` 是一个 Unity 本地包（`package.json`，名为 `com.spatiallife.core`），`unity/` 通过 `"file:../../core/src"` 引用它。
- 每个模块目录同时放一个 `.csproj`（供 dotnet 构建和测试）和一个 `.asmdef`（供 Unity 编译）。两者的引用都必须与 `core/module-dependencies.json` 一致，所有 asmdef 都设置 `noEngineReferences: true`。
- 构建产物通过 `UseArtifactsOutput` 输出到 `core/artifacts/`，避免 Unity 把 `bin/`、`obj/` 当成源码导入。
- 测试项目放在 `core/tests/`，位于 Unity 包之外。
- 语言版本锁定为 C# 9，目标框架为 `netstandard2.1`。

## 备选方案

| 方案 | 不选的原因 |
|---|---|
| 预编译 DLL 放进 Unity | 每次改动都要重新构建再拷贝，调试不便 |
| 只用 asmdef，在 Unity Test Runner 里测试 | CI 需要 Unity 许可证和 Editor，测试很慢 |
| 引擎直接写在 Unity 工程里 | 无法保证 core 不依赖 Unity，PC 端和测试都会被绑定在 Unity 上 |

## 后果

- 新增模块要同时维护 csproj 和 asmdef，由 ArchitectureTests 保证两者一致。
- Unity 会在 `core/src/` 中生成 `.meta` 文件，这些文件需要提交。
- 需要在 SP10 验证：IL2CPP 构建、SQLite 原生库、配置解析（YamlDotNet）在 Quest 上都能正常工作。
