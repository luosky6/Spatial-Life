# 参与开发

本文件只给入口，规则写在下面链接的文档里（一个事实只写在一处）。

1. 读 [AGENTS.md](AGENTS.md)：硬性规则、改动边界、完成定义。人和编码 Agent 遵守同一套约定。
2. 读 [docs/README.md](docs/README.md) 找到你需要的文档；当前阶段见 [m0-plan](docs/spikes/m0-plan.md)。
3. 环境准备：`make setup`（启用提交钩子），开发要求见 [README.md](README.md#开发)。
4. 工作单位是切片或验证项，流程见 [agent-collaboration.md](docs/architecture/agent-collaboration.md)。
5. 提交前运行 `make verify`；提交信息格式与署名规则见 [git.md](docs/conventions/git.md)。
