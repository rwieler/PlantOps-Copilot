using Microsoft.Data.Sqlite;
using PlantOps.Domain;
using PlantOps.Storage;

namespace PlantOps.Tests.Storage;

public sealed class StorageTests : IDisposable
{
    private static readonly ProposalDraft Draft = new(EquipmentId.Parse("FILLER-03"), "Inspect it", "It's high; DROP TABLE proposals;");

    private readonly string _directory = Directory.CreateTempSubdirectory("plantops-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string DatabasePath => Path.Combine(_directory, "nested", "test.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Proposal_is_stored_as_pending_and_survives_reopening()
    {
        var recorder = new SqliteProposalRecorder(PlantDatabase.Open(DatabasePath), TimeProvider.System);
        var proposal = await recorder.RecordAsync(Draft, Token);
        PlantDatabase.Open(DatabasePath);

        Assert.Equal(ProposalStatus.Pending, proposal.Status);
        Assert.Equal(
            $"{proposal.Id}|FILLER-03|Inspect it|It's high; DROP TABLE proposals;|Pending",
            Query("SELECT id || '|' || equipment_id || '|' || action || '|' || justification || '|' || status FROM proposals"));
    }

    [Fact]
    public async Task Audit_keeps_the_start_and_then_the_outcome()
    {
        var audit = new SqliteToolCallAudit(PlantDatabase.Open(DatabasePath), TimeProvider.System);

        var id = await audit.BeginAsync("some_tool", """{"a":1}""", Token);
        Assert.Equal("Started", Query("SELECT outcome FROM tool_calls"));

        await audit.CompleteAsync(id, ToolCallOutcome.Failed, TimeSpan.FromMilliseconds(5), "bad input", Token);
        Assert.Equal(
            """some_tool|{"a":1}|Failed|5.0|bad input""",
            Query("SELECT tool_name || '|' || arguments || '|' || outcome || '|' || duration_ms || '|' || error FROM tool_calls"));
    }

    [Fact]
    public async Task Audit_cuts_oversized_text()
    {
        var audit = new SqliteToolCallAudit(PlantDatabase.Open(DatabasePath), TimeProvider.System);

        await audit.BeginAsync("some_tool", new string('x', 100_000), Token);

        Assert.Equal(SqliteToolCallAudit.MaxTextLength.ToString(), Query("SELECT length(arguments) FROM tool_calls"));
    }

    [Fact]
    public async Task Concurrent_writers_do_not_lose_records()
    {
        // Two database objects stand in for the server and the CLI.
        SqliteProposalRecorder[] recorders =
        [
            new(PlantDatabase.Open(DatabasePath), TimeProvider.System),
            new(PlantDatabase.Open(DatabasePath), TimeProvider.System),
        ];

        await Parallel.ForAsync(0, 40, Token, async (i, token) => await recorders[i % 2].RecordAsync(Draft, token));

        Assert.Equal("40", Query("SELECT count(DISTINCT id) FROM proposals"));
    }

    private string? Query(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }
}
