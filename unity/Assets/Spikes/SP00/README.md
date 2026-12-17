# SP00 实验脚本

**未在 Unity 中验证**：编写时还没有 Unity 工程，这些脚本从未编译或运行过。API 依据 MRUK v210 官方参考和 Meta 文档。建工程和运行步骤见 [device-tests.md](../../../../docs/handover/device-tests.md) 的 DT-001、DT-002。代码可丢弃。

| 脚本 | 作用 |
|---|---|
| `Sp00RoomReport.cs` | 请求空间数据权限，从设备加载房间，打印平面与家具包围盒 |
| `Sp00FloorCube.cs` | 房间加载后在地面放一个立方体 |
| `Sp00FrameStats.cs` | 请求目标刷新率，定期打印帧时间与刷新率 |

日志统一以 `[SP00]` 开头。脚本不放 asmdef，编入默认程序集。
