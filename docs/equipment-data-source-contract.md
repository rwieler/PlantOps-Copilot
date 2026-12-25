# `IEquipmentDataSource` contract

`IEquipmentDataSource` is the only way the rest of the system reads plant data. The simulator
implements it today. An OPC UA adapter is planned and is **not implemented yet**.

- Interface: [`src/PlantOps.Domain/IEquipmentDataSource.cs`](../src/PlantOps.Domain/IEquipmentDataSource.cs)
- Contract tests: [`EquipmentDataSourceContractTests`](../tests/PlantOps.Tests/Contracts/EquipmentDataSourceContractTests.cs)

## Rules

| Topic | Rule |
|---|---|
| Access | Read-only. An implementation never writes to the plant. |
| Unknown equipment | `GetStatusAsync` and `GetEventHistoryAsync` return `null`, never empty data. |
| Unreachable source | Throw `DataSourceUnavailableException`, including on timeout. Never return empty lists or stale data as if it were current. |
| Cancellation | Throw `OperationCanceledException`. Do not wrap it in `DataSourceUnavailableException`. |
| Time | Every timestamp is UTC (offset zero). `AsOf` is plant time and readings are never newer than it. |
| Reading quality | `Value` is `null` if and only if `Quality` is `Bad`. |
| Equipment order | Flow order: a machine comes after the one that feeds it. |
| Active alarms | Newest first. The severity filter is an exact match, not a minimum. |
| History interval | Half-open: `From` is included, `To` is excluded. |
| History order | Chronological. |
| History limit | Keep the most recent events and set `Truncated` when older ones were dropped. |
| Concurrency | All methods can be called concurrently. |

## Testing an implementation

Inherit from `EquipmentDataSourceContractTests` and provide:

| Member | Requirement |
|---|---|
| `CreateAsync()` | A source with at least two active alarms of different severities |
| `KnownId`, `HistoryStart`, `HistoryEnd` | A machine with at least three events in that interval, not all at the same instant, and no more than 200 |
| `CreateUnavailableAsync()` | A source whose backend is unreachable, such as an endpoint with nothing listening |

The base implementation of `CreateUnavailableAsync()` returns `null`, which skips the test. That is
acceptable only for in-memory sources, so an OPC UA adapter must override it.

The contract tests do not cover concurrency or a connection lost midway. An adapter that holds a
session needs its own tests for:

- parallel calls over the same session
- a connection that drops during a call, and recovery afterwards
- a server that accepts the connection but never answers (timeout)
- mapping of good, uncertain and bad status codes to `DataQuality`

## Open decisions for the OPC UA adapter

- How node ids map to `EquipmentId` and signal names. Keep this in configuration.
- How the server's alarm severity (1 to 1000 in OPC UA) maps to the four `AlarmSeverity` levels.
- Where event history comes from if the server does not support historical access.
