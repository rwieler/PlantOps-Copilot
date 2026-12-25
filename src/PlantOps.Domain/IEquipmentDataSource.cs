namespace PlantOps.Domain;

/// <summary>
/// Read-only access to plant data. The full contract is in <c>docs/equipment-data-source-contract.md</c>
/// and is enforced by <c>EquipmentDataSourceContractTests</c>.
/// </summary>
/// <remarks>
/// Every method may be called concurrently, returns UTC timestamps, throws
/// <see cref="OperationCanceledException"/> when cancelled and
/// <see cref="DataSourceUnavailableException"/> when the source cannot be reached.
/// </remarks>
public interface IEquipmentDataSource
{
    /// <summary>Lists all machines, ordered from the start to the end of the line.</summary>
    Task<IReadOnlyList<Equipment>> ListEquipmentAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets the current status, or null when the equipment does not exist.</summary>
    Task<EquipmentStatus?> GetStatusAsync(EquipmentId equipmentId, CancellationToken cancellationToken = default);

    /// <summary>Lists active alarms, newest first.</summary>
    /// <param name="severity">When set, only alarms with exactly this severity are returned.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync(
        AlarmSeverity? severity = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets past events in chronological order, or null when the equipment does not exist.
    /// When there are more events than the limit, the most recent ones are kept.
    /// </summary>
    Task<EventHistory?> GetEventHistoryAsync(EventHistoryQuery query, CancellationToken cancellationToken = default);
}
