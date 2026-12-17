# 配置体系

> 状态：生效 · 更新：2026-12-17 · 关联：FR-12、ADR-0002 · SPEC §3.1、§14

## 1. 目标

- **所有可调参数都可配置**：阈值、频率、预算、端点、权限、模块开关、Provider 选择。
- **加载前先校验**：拼错的键、越界的值、明文密钥，在启动时（以及 CI 中）就报错，而不是运行时静默失效。
- **同一份 core 代码，换一个配置档就是不同的运行形态**：Quest Lite、PC Full、无设备开发。

## 2. 分层与合并顺序

后加载的覆盖先加载的。对象按键深度合并，标量和数组整体替换。

| 层 | 位置 | 内容 | 是否提交 |
|---|---|---|---|
| 1. 默认值 | `config/defaults/<section>.yaml` | 每个文件一个顶层 section，必须包含该 section 的全部键 | 是 |
| 2. 配置档 | `config/profiles/<profile>.yaml` | 只写与默认值不同的键 | 是 |
| 3. 本机覆盖 | `config/local/local.yaml`（开发）；设备上为用户配置目录 | 机器相关的调整 | 否 |
| 4. 运行时设置 | 用户在应用内修改，存入 State Store，带版本号 | 用户偏好 | 不适用 |

规则：

- **覆盖层不能新增键。** 新键必须先加进 defaults 和 schema；`check_config.py` 和运行时加载器都会拒绝未知的键。
- 配置档目前有三个：`quest-lite`、`pc-full`、`dev`（全部使用 Mock，无需设备和 Key）。
- 只有 schema 中标为可热更新的键才能在运行时改动（后续在 schema 中用 `x-hot-reload: true` 标记），其余需要重启。

## 3. Schema

- 每个 section 对应 `schema/config/<section>.schema.json`，使用 JSON Schema 2020-12，`additionalProperties: false`。
- 枚举值、取值范围、不可关闭的项（例如 `permissions.virtual_assets.respect_user_locks` 固定为 `true`）都写进 schema。
- C# 侧每个 section 对应一个强类型 Options 类（放在使用它的模块里），由 Infrastructure 负责加载和校验。
- 内容包（角色包、人格）的 schema 在 `schema/content/`。

## 4. 密钥

- 配置里只能写引用：`secret://<group>/<name>`，例如 `secret://deepseek/api_key`。schema 会拒绝明文，`check_config.py` 也会扫描疑似 Key 的字符串。
- 解析由 `ISecretStore` 完成：

| 平台 | 存储 |
|---|---|
| Quest（Android） | Android Keystore 加密存储 |
| Windows PC | DPAPI（用户级） |
| 开发 / CI | 环境变量 `SPATIALLIFE_SECRET_<GROUP>_<NAME>`（大写），例如 `SPATIALLIFE_SECRET_DEEPSEEK_API_KEY` |

- 密钥不进日志、存档或同步内容（SPEC §15）。

## 5. 新增一个配置项的步骤

1. 在 `config/defaults/<section>.yaml` 中加入键和默认值，并用注释说明用途和单位。
2. 在 `schema/config/<section>.schema.json` 中加入约束。
3. 在对应模块的 Options 类中加入属性。
4. 运行 `make check-config`。
5. 修改默认值属于“要先问”的事项（AGENTS.md §1.2）；如果默认值是暂定的，登记到 open-questions。

## 6. 角色包

角色包（SPEC §8.1）是一个目录，结构如下：

```
<pack-id>/
├── pack.yaml        # 清单（pack.schema.json）
├── persona.yaml     # 人格（persona.schema.json）
├── activities.yaml  # 生活活动定义（Life 切片设计时补充 schema）
└── model.vrm        # VRM 模型
```

- 仓库内只有 `content/packs/default/`。用户的包（例如大肥鱼）放在设备的用户目录；开发时放在 `assets-local/packs/`，不提交。
- `runtime.pack` 用来选择当前使用的包。
