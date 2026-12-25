namespace PlantOps.Domain;

/// <summary>A machine on the line.</summary>
/// <param name="Id">Unique identifier.</param>
/// <param name="Name">Human-readable name.</param>
/// <param name="UpstreamId">The machine that feeds this one, or null for the first in the line.</param>
public sealed record Equipment(EquipmentId Id, string Name, EquipmentId? UpstreamId);
