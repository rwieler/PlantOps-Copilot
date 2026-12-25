using PlantOps.Domain;

namespace PlantOps.Simulator;

/// <summary>
/// Serves one scenario from memory. The same scenario and seed always give the same data.
/// Immutable after construction, so it is safe for concurrent use.
/// </summary>
public sealed class SimulatedEquipmentDataSource : IEquipmentDataSource
{
    public const int DefaultSeed = 20260115;

    private readonly IReadOnlyDictionary<EquipmentId, MachineTimeline> _machines;
    private readonly IReadOnlyList<Equipment> _equipment;
    private readonly IReadOnlyList<Alarm> _alarms;

    public SimulatedEquipmentDataSource(Scenario scenario, int seed = DefaultSeed)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        _machines = Timeline.Build(scenario, seed);
        _equipment = [.. PlantLine.Machines.Select(m => m.Equipment)];
        _alarms = [.. scenario.Alarms.OrderByDescending(a => a.RaisedAt)];
    }

    public Task<IReadOnlyList<Equipment>> ListEquipmentAsync(CancellationToken cancellationToken = default) =>
        Complete(_equipment, cancellationToken);

    public Task<EquipmentStatus?> GetStatusAsync(
        EquipmentId equipmentId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(equipmentId);
        return Complete(_machines.GetValueOrDefault(equipmentId)?.Status, cancellationToken);
    }

    public Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync(
        AlarmSeverity? severity = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Alarm> alarms = severity is null ? _alarms : [.. _alarms.Where(a => a.Severity == severity)];
        return Complete(alarms, cancellationToken);
    }

    public Task<EventHistory?> GetEventHistoryAsync(
        EventHistoryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!_machines.TryGetValue(query.EquipmentId, out var machine))
        {
            return Complete<EventHistory?>(null, cancellationToken);
        }

        var matches = machine.Events.Where(e => e.Timestamp >= query.From && e.Timestamp < query.To).ToList();
        var history = new EventHistory([.. matches.TakeLast(query.Limit)], matches.Count > query.Limit);
        return Complete<EventHistory?>(history, cancellationToken);
    }

    private static Task<T> Complete<T>(T value, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<T>(cancellationToken)
            : Task.FromResult(value);
}
