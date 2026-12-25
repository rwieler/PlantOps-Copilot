using System.Globalization;
using PlantOps.Domain;

namespace PlantOps.Storage;

public sealed class SqliteToolCallAudit(PlantDatabase database, TimeProvider timeProvider) : IToolCallAudit
{
    /// <summary>Longer texts are cut, so a caller cannot fill the disk with a single request.</summary>
    public const int MaxTextLength = 4000;

    public async Task<long> BeginAsync(string toolName, string arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolName);
        ArgumentNullException.ThrowIfNull(arguments);

        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tool_calls (started_at, tool_name, arguments, outcome)
            VALUES ($startedAt, $toolName, $arguments, $outcome)
            RETURNING id;
            """;
        command.Parameters.AddWithValue(
            "$startedAt", timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$toolName", Cut(toolName));
        command.Parameters.AddWithValue("$arguments", Cut(arguments));
        command.Parameters.AddWithValue("$outcome", nameof(ToolCallOutcome.Started));
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task CompleteAsync(
        long id,
        ToolCallOutcome outcome,
        TimeSpan duration,
        string? errorMessage = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = database.Connect();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE tool_calls SET outcome = $outcome, duration_ms = $duration, error = $error WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$outcome", outcome.ToString());
        command.Parameters.AddWithValue("$duration", duration.TotalMilliseconds);
        command.Parameters.AddWithValue("$error", errorMessage is null ? DBNull.Value : Cut(errorMessage));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Cut(string text) => text.Length <= MaxTextLength ? text : text[..MaxTextLength];
}
