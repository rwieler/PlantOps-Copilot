using System.Globalization;
using Microsoft.Data.Sqlite;
using PlantOps.Domain;

namespace PlantOps.Storage;

public sealed class SqliteProposalReviewer(PlantDatabase database, TimeProvider timeProvider) : IProposalReviewer
{
    private const string Select = "SELECT id, equipment_id, action, justification, status, created_at FROM proposals";

    public async Task<IReadOnlyList<ActionProposal>> ListAsync(
        ProposalStatus? status = null, CancellationToken cancellationToken = default)
    {
        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = Select + " WHERE $status IS NULL OR status = $status ORDER BY id;";
        command.Parameters.AddWithValue("$status", status is null ? DBNull.Value : status.ToString());
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<ActionProposal?> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = Select + " WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return (await ReadAsync(command, cancellationToken)).SingleOrDefault();
    }

    public async Task<bool> DecideAsync(
        long id, ProposalStatus decision, string decidedBy, CancellationToken cancellationToken = default)
    {
        if (decision is not (ProposalStatus.Approved or ProposalStatus.Rejected))
        {
            throw new ArgumentOutOfRangeException(nameof(decision));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(decidedBy);

        await using var connection = database.Connect();
        await using var transaction = connection.BeginTransaction();
        await using var update = connection.CreateCommand();
        update.Transaction = transaction;

        // The condition on the status makes two simultaneous decisions safe: only the first one matches.
        update.CommandText = "UPDATE proposals SET status = $decision WHERE id = $id AND status = 'Pending';";
        update.Parameters.AddWithValue("$id", id);
        update.Parameters.AddWithValue("$decision", decision.ToString());
        if (await update.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return false;
        }

        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO proposal_decisions (proposal_id, decision, decided_by, decided_at)
            VALUES ($id, $decision, $decidedBy, $decidedAt);
            """;
        insert.Parameters.AddWithValue("$id", id);
        insert.Parameters.AddWithValue("$decision", decision.ToString());
        insert.Parameters.AddWithValue("$decidedBy", decidedBy);
        insert.Parameters.AddWithValue("$decidedAt", timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        await insert.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<IReadOnlyList<ActionProposal>> ReadAsync(
        SqliteCommand command, CancellationToken cancellationToken)
    {
        var proposals = new List<ActionProposal>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            proposals.Add(new(
                reader.GetInt64(0),
                EquipmentId.Parse(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                Enum.Parse<ProposalStatus>(reader.GetString(4)),
                DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture)));
        }

        return proposals;
    }
}
