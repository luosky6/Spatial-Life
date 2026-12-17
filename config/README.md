# config

分层配置：`defaults/`（全部键）→ `profiles/<profile>.yaml`（差异）→ `local/local.yaml`（本机覆盖，不提交）。每个 section 都由 [`schema/config/`](../schema/config/) 校验，运行 `make check-config`。规则与密钥处理见 [configuration.md](../docs/architecture/configuration.md)。
