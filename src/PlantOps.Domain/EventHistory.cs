namespace PlantOps.Domain;

/// <summary>
/// A validated request for past events in the half-open interval [<see cref="From"/>, <see cref="To"/>).
/// </summary>
public sealed record EventHistoryQuery
{
    public const int MaxLimit = 200;

    public EventHistoryQuery(EquipmentId equipmentId, DateTimeOffset from, DateTimeOffset to, int limit = MaxLimit)
    {
        ArgumentNullException.ThrowIfNull(equipmentId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, to);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxLimit);

        EquipmentId = equipmentId;
        From = from.ToUniversalTime();
        To = to.ToUniversalTime();
        Limit = limit;
    }

    public EquipmentId EquipmentId { get; }

    public DateTimeOffset From { get; }

    public DateTimeOffset To { get; }

    public int Limit { get; }
}

/// <summary>Events in chronological order.</summary>
/// <param name="Truncated">True when older events in the interval were dropped to respect the limit.</param>
public sealed record EventHistory(IReadOnlyList<EquipmentEvent> Events, bool Truncated);
