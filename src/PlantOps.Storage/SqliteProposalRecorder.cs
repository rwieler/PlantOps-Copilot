using System.Globalization;
using PlantOps.Domain;

namespace PlantOps.Storage;

public sealed class SqliteProposalRecorder(PlantDatabase database, TimeProvider timeProvider) : IProposalRecorder
{
    public async Task<ActionProposal> RecordAsync(ProposalDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var createdAt = timeProvider.GetUtcNow();
        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO proposals (equipment_id, action, justification, status, created_at)
            VALUES ($equipmentId, $action, $justification, $status, $createdAt)
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$equipmentId", draft.EquipmentId.Value);
        command.Parameters.AddWithValue("$action", draft.Action);
        command.Parameters.AddWithValue("$justification", draft.Justification);
        command.Parameters.AddWithValue("$status", nameof(ProposalStatus.Pending));
        command.Parameters.AddWithValue("$createdAt", createdAt.ToString("O", CultureInfo.InvariantCulture));

        var id = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        return new(id, draft.EquipmentId, draft.Action, draft.Justification, ProposalStatus.Pending, createdAt);
    }
}
