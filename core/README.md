# core

纯 C# 核心库，Quest（Unity）与 PC 共用。模块与依赖方向见 [modules.md](../docs/architecture/modules.md)，构建方式见 [ADR-0001](../docs/architecture/adr/0001-core-dual-build.md)。

- `src/`：每个模块一个目录，同时包含 `.csproj`（dotnet 用）和 `.asmdef`（Unity 用）；`src/` 本身是 Unity 本地包 `com.spatiallife.core`。
- `tests/`：xUnit 测试；`SpatialLife.ArchitectureTests` 检查模块边界。
- `module-dependencies.json`：允许的模块引用，唯一来源。
- 常用命令：`make core-build`、`make core-test`。只能使用 C# 9 语法（[coding.md](../docs/conventions/coding.md)）。
