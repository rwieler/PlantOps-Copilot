using PlantOps.Domain;

namespace PlantOps.Simulator;

/// <summary>
/// The known cause of a scenario. For tests and evals only: it must never reach
/// <see cref="IEquipmentDataSource"/>, the MCP tools or the model.
/// </summary>
/// <param name="CauseId">Stable key used to score answers.</param>
public sealed record GroundTruth(string CauseId, EquipmentId EquipmentId, string Description);

/// <summary>A failure with a known cause.</summary>
public sealed class Scenario
{
    /// <summary>Identifier used to select the scenario, such as <c>filler-low-fill</c>.</summary>
    public required string Id { get; init; }

    public required GroundTruth GroundTruth { get; init; }

    internal IReadOnlyList<SignalDrift> Drifts { get; init; } = [];

    /// <summary>When set, this machine faults and the rest of the line starves or blocks.</summary>
    internal MachineStop? Stop { get; init; }

    internal IReadOnlyList<Alarm> Alarms { get; init; } = [];

    internal IReadOnlyList<EquipmentEvent> Notes { get; init; } = [];
}

/// <summary>A linear move from the nominal value to <paramref name="EndValue"/>, which is held afterwards.</summary>
internal sealed record SignalDrift(
    EquipmentId EquipmentId,
    string Signal,
    DateTimeOffset Start,
    DateTimeOffset End,
    double EndValue);

internal sealed record MachineStop(EquipmentId EquipmentId, DateTimeOffset At);
