using Microsoft.Data.Sqlite;
using PlantOps.Agent;
using PlantOps.Domain;
using PlantOps.Storage;

namespace PlantOps.Tests.Agent;

public sealed class ProposalReviewTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("plantops-").FullName;
    private readonly PlantDatabase _database;
    private readonly SqliteProposalReviewer _reviewer;
    private readonly StringWriter _output = new();

    public ProposalReviewTests()
    {
        _database = PlantDatabase.Open(Path.Combine(_directory, "test.db"));
        _reviewer = new(_database, TimeProvider.System);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _output.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData(ProposalStatus.Approved, "approve")]
    [InlineData(ProposalStatus.Rejected, "reject")]
    public async Task Person_decides_by_typing_the_decision_and_the_number(ProposalStatus decision, string verb)
    {
        var id = await AddAsync();

        Assert.Equal(0, await Review($"{verb} {id}").DecideAsync(id, decision, Token));

        Assert.Equal(decision, await StatusAsync(id));
        Assert.Contains("Inspect the filter", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Nothing was executed", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("y")]
    [InlineData("approve")]
    [InlineData("approve 999")]
    [InlineData("reject 1")]
    public async Task Any_other_reply_changes_nothing(string reply)
    {
        var id = await AddAsync();

        Assert.Equal(1, await Review(reply).DecideAsync(id, ProposalStatus.Approved, Token));

        Assert.Equal(ProposalStatus.Pending, await StatusAsync(id));
    }

    [Fact]
    public async Task Piped_confirmation_is_refused()
    {
        var id = await AddAsync();

        Assert.Equal(1, await Review($"approve {id}", interactive: false).DecideAsync(id, ProposalStatus.Approved, Token));

        Assert.Equal(ProposalStatus.Pending, await StatusAsync(id));
    }

    [Fact]
    public async Task Decision_is_final_and_records_who_made_it()
    {
        var id = await AddAsync();

        Assert.True(await _reviewer.DecideAsync(id, ProposalStatus.Rejected, "first", Token));
        Assert.False(await _reviewer.DecideAsync(id, ProposalStatus.Approved, "second", Token));

        Assert.Equal(ProposalStatus.Rejected, await StatusAsync(id));
        using var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, "test.db")}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT decision || '|' || decided_by FROM proposal_decisions";
        Assert.Equal("Rejected|first", command.ExecuteScalar());
    }

    [Fact]
    public async Task Simultaneous_decisions_have_a_single_winner()
    {
        var id = await AddAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(
            () => _reviewer.DecideAsync(id, i % 2 == 0 ? ProposalStatus.Approved : ProposalStatus.Rejected, $"user{i}", Token), Token)));

        Assert.Single(results, won => won);
    }

    [Fact]
    public async Task Pending_is_not_a_decision_and_missing_proposals_are_reported()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _reviewer.DecideAsync(1, ProposalStatus.Pending, "user", Token));
        Assert.Equal(1, await Review("approve 5").DecideAsync(5, ProposalStatus.Approved, Token));
        Assert.Contains("does not exist", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_shows_pending_proposals_unless_all_are_requested()
    {
        var decided = await AddAsync();
        await AddAsync();
        await _reviewer.DecideAsync(decided, ProposalStatus.Approved, "user", Token);

        Assert.Single(await _reviewer.ListAsync(ProposalStatus.Pending, Token));
        await Review("").ListAsync(all: true, Token);

        Assert.Contains($"#{decided} [Approved]", _output.ToString(), StringComparison.Ordinal);
    }

    private async Task<long> AddAsync() =>
        (await new SqliteProposalRecorder(_database, TimeProvider.System).RecordAsync(
            new(EquipmentId.Parse("FILLER-03"), "Inspect the filter", "Pressure is high"), Token)).Id;

    private async Task<ProposalStatus> StatusAsync(long id) => (await _reviewer.GetAsync(id, Token))!.Status;

    private ProposalReview Review(string reply, bool interactive = true) =>
        new(_reviewer, new StringReader(reply), _output, interactive, "tester");
}
