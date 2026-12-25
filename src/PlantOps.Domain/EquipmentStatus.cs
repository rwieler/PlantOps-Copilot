namespace PlantOps.Domain;

public enum EquipmentState
{
    /// <summary>The source cannot tell the state, for example after losing communication.</summary>
    Unknown = 0,
    Running,

    /// <summary>Waiting for bottles from upstream.</summary>
    Starved,

    /// <summary>Waiting for space downstream.</summary>
    Blocked,

    /// <summary>Stopped on purpose, for example by an operator.</summary>
    Stopped,

    /// <summary>Stopped by its own fault.</summary>
    Faulted,
}

public enum DataQuality
{
    Bad = 0,
    Uncertain,
    Good,
}

/// <summary>A single process value.</summary>
/// <param name="Name">Signal name, unique within the equipment.</param>
/// <param name="Value">Measured value. Null when <paramref name="Quality"/> is <see cref="DataQuality.Bad"/>.</param>
/// <param name="Unit">Engineering unit.</param>
/// <param name="Quality">How far the value can be trusted.</param>
/// <param name="Timestamp">When the value was measured (UTC). May be older than the status itself.</param>
public sealed record Reading(string Name, double? Value, string Unit, DataQuality Quality, DateTimeOffset Timestamp);

/// <summary>A snapshot of one machine.</summary>
/// <param name="AsOf">Plant time of the snapshot (UTC). Use it, not the host clock, as "now".</param>
public sealed record EquipmentStatus(
    Equipment Equipment,
    EquipmentState State,
    DateTimeOffset AsOf,
    IReadOnlyList<Reading> Readings);
