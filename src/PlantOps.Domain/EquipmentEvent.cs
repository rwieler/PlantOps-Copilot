namespace PlantOps.Domain;

public enum EquipmentEventType
{
    StateChanged,
    AlarmRaised,
    AlarmCleared,
    Measurement,
    OperatorNote,
}

/// <summary>Something that happened on a machine.</summary>
/// <param name="Timestamp">When it happened (UTC).</param>
/// <param name="AlarmCode">Set only for alarm events.</param>
public sealed record EquipmentEvent(
    DateTimeOffset Timestamp,
    EquipmentId EquipmentId,
    EquipmentEventType Type,
    string Message,
    string? AlarmCode = null);
