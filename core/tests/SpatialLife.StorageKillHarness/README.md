# SpatialLife.StorageKillHarness

Child process for the S01 kill tests (S01-AC-13, AC-14) and the storage benchmark. Not shipped.

```bash
dotnet core/artifacts/bin/SpatialLife.StorageKillHarness/debug/SpatialLife.StorageKillHarness.dll append   <db> <batch> [full|normal]
dotnet core/artifacts/bin/SpatialLife.StorageKillHarness/debug/SpatialLife.StorageKillHarness.dll snapshot <db> <batch> <bytes> [full|normal]
dotnet core/artifacts/bin/SpatialLife.StorageKillHarness/debug/SpatialLife.StorageKillHarness.dll bench    <db> <count> <batch> [full|normal]
```

`Workloads.cs` holds the logic and uses only Abstractions types, so SP10 can reuse it on Quest.
Runbook for Unity / Quest: [sp10-handoff.md](../../../docs/slices/S01-event-store/sp10-handoff.md).
