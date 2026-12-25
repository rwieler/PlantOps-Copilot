namespace PlantOps.Domain;

public enum AlarmSeverity
{
    Low = 1,
    Medium,
    High,
    Critical,
}

/// <summary>An alarm that is currently active.</summary>
/// <param name="Code">Alarm code as documented in the manuals, such as <c>FIL-101</c>.</param>
/// <param name="RaisedAt">When the alarm became active (UTC).</param>
public sealed record Alarm(
    EquipmentId EquipmentId,
    string Code,
    AlarmSeverity Severity,
    string Message,
    DateTimeOffset RaisedAt);
