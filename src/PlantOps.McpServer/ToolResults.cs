using PlantOps.Domain;

namespace PlantOps.McpServer;

// The JSON seen by the model. Kept apart from the domain so either can change without the other.

public sealed record StatusResult(
    string EquipmentId,
    string Name,
    string? UpstreamEquipmentId,
    EquipmentState State,
    DateTimeOffset PlantTime,
    IReadOnlyList<Reading> Readings);

public sealed record AlarmResult(
    string EquipmentId, string Code, AlarmSeverity Severity, string Message, DateTimeOffset RaisedAt);

public sealed record AlarmListResult(IReadOnlyList<AlarmResult> Alarms);

public sealed record EventResult(DateTimeOffset Timestamp, EquipmentEventType Type, string? AlarmCode, string Message);

/// <param name="Truncated">True when older events were left out. Ask for an earlier interval to see them.</param>
public sealed record EventHistoryResult(string EquipmentId, IReadOnlyList<EventResult> Events, bool Truncated);

public sealed record ProposalResult(long ProposalId, ProposalStatus Status, string Note);

public sealed record ManualSearchResult(IReadOnlyList<ManualPassage> Passages);
