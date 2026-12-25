using PlantOps.Domain;

namespace PlantOps.Tests.Contracts;

/// <summary>
/// Behavior every <see cref="IEquipmentDataSource"/> must have. To test a new implementation, inherit
/// from this class and point it at a source that contains the data described by the abstract members.
/// </summary>
public abstract class EquipmentDataSourceContractTests
{
    private static readonly EquipmentId UnknownId = EquipmentId.Parse("GHOST-99");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A machine with at least 3 events between <see cref="HistoryStart"/> and <see cref="HistoryEnd"/>.</summary>
    protected abstract EquipmentId KnownId { get; }

    protected abstract DateTimeOffset HistoryStart { get; }

    protected abstract DateTimeOffset HistoryEnd { get; }

    /// <summary>Creates a source with at least 2 active alarms of different severities.</summary>
    protected abstract Task<IEquipmentDataSource> CreateAsync();

    /// <summary>
    /// Creates a source whose backend cannot be reached. Return null only when that cannot happen,
    /// as with in-memory data; the test is then skipped.
    /// </summary>
    protected virtual Task<IEquipmentDataSource?> CreateUnavailableAsync() =>
        Task.FromResult<IEquipmentDataSource?>(null);

    [Fact]
    public async Task Equipment_ids_are_unique_and_include_the_known_machine()
    {
        var ids = (await (await CreateAsync()).ListEquipmentAsync(Token)).Select(e => e.Id).ToList();

        Assert.Contains(KnownId, ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public async Task Equipment_is_listed_after_the_machine_that_feeds_it()
    {
        var seen = new HashSet<EquipmentId>();
        foreach (var equipment in await (await CreateAsync()).ListEquipmentAsync(Token))
        {
            Assert.True(equipment.UpstreamId is null || seen.Contains(equipment.UpstreamId));
            seen.Add(equipment.Id);
        }
    }

    [Fact]
    public async Task Status_describes_the_requested_machine_in_utc()
    {
        var status = await (await CreateAsync()).GetStatusAsync(KnownId, Token);

        Assert.NotNull(status);
        Assert.Equal(KnownId, status.Equipment.Id);
        Assert.Equal(TimeSpan.Zero, status.AsOf.Offset);
        Assert.NotEmpty(status.Readings);
        Assert.All(status.Readings, r =>
        {
            Assert.Equal(TimeSpan.Zero, r.Timestamp.Offset);
            Assert.True(r.Timestamp <= status.AsOf);
            Assert.Equal(r.Quality == DataQuality.Bad, r.Value is null);
        });
    }

    [Fact]
    public async Task Unknown_equipment_returns_null_instead_of_empty_data()
    {
        var source = await CreateAsync();

        Assert.Null(await source.GetStatusAsync(UnknownId, Token));
        Assert.Null(await source.GetEventHistoryAsync(new(UnknownId, HistoryStart, HistoryEnd), Token));
    }

    [Fact]
    public async Task Active_alarms_are_newest_first_in_utc()
    {
        var alarms = await (await CreateAsync()).GetActiveAlarmsAsync(cancellationToken: Token);

        Assert.True(alarms.Count >= 2);
        Assert.Equal(alarms.OrderByDescending(a => a.RaisedAt), alarms);
        Assert.All(alarms, a => Assert.Equal(TimeSpan.Zero, a.RaisedAt.Offset));
    }

    [Fact]
    public async Task Severity_filter_is_an_exact_match()
    {
        var source = await CreateAsync();
        var all = await source.GetActiveAlarmsAsync(cancellationToken: Token);
        Assert.True(all.Select(a => a.Severity).Distinct().Count() >= 2);

        foreach (var severity in Enum.GetValues<AlarmSeverity>())
        {
            Assert.Equal(all.Where(a => a.Severity == severity), await source.GetActiveAlarmsAsync(severity, Token));
        }
    }

    [Fact]
    public async Task History_is_chronological_in_utc_and_only_for_the_requested_machine()
    {
        var history = await GetHistoryAsync(HistoryStart, HistoryEnd);

        Assert.False(history.Truncated);
        Assert.True(history.Events.Count >= 3);
        Assert.Equal(history.Events.OrderBy(e => e.Timestamp), history.Events);
        Assert.All(history.Events, e =>
        {
            Assert.Equal(KnownId, e.EquipmentId);
            Assert.Equal(TimeSpan.Zero, e.Timestamp.Offset);
        });
    }

    [Fact]
    public async Task History_includes_the_start_and_excludes_the_end()
    {
        var all = (await GetHistoryAsync(HistoryStart, HistoryEnd)).Events;
        var first = all[0].Timestamp;
        var last = all[^1].Timestamp;
        Assert.True(first < last);

        var events = (await GetHistoryAsync(first, last)).Events;

        Assert.Equal(all.Where(e => e.Timestamp < last), events);
    }

    [Fact]
    public async Task History_over_the_limit_keeps_the_most_recent_events()
    {
        var all = (await GetHistoryAsync(HistoryStart, HistoryEnd)).Events;

        var limited = await GetHistoryAsync(HistoryStart, HistoryEnd, limit: 2);

        Assert.True(limited.Truncated);
        Assert.Equal(all.TakeLast(2), limited.Events);
    }

    [Fact]
    public async Task History_exactly_at_the_limit_is_not_truncated()
    {
        var all = (await GetHistoryAsync(HistoryStart, HistoryEnd)).Events;

        Assert.False((await GetHistoryAsync(HistoryStart, HistoryEnd, all.Count)).Truncated);
    }

    [Fact]
    public async Task History_without_events_is_empty_and_not_null()
    {
        var history = await GetHistoryAsync(HistoryStart.AddYears(-10), HistoryStart.AddYears(-9));

        Assert.Empty(history.Events);
        Assert.False(history.Truncated);
    }

    [Fact]
    public async Task Cancelled_calls_throw()
    {
        var source = await CreateAsync();
        var cancelled = new CancellationToken(canceled: true);

        await AssertAllThrowAsync<OperationCanceledException>(source, cancelled);
    }

    [Fact]
    public async Task Unreachable_backend_throws_instead_of_returning_no_data()
    {
        var source = await CreateUnavailableAsync();
        Assert.SkipWhen(source is null, "This source is in-memory and cannot be unreachable.");

        await AssertAllThrowAsync<DataSourceUnavailableException>(source, Token);
    }

    private async Task<EventHistory> GetHistoryAsync(
        DateTimeOffset from, DateTimeOffset to, int limit = EventHistoryQuery.MaxLimit)
    {
        var source = await CreateAsync();
        var history = await source.GetEventHistoryAsync(new(KnownId, from, to, limit), Token);
        Assert.NotNull(history);
        return history;
    }

    private async Task AssertAllThrowAsync<TException>(IEquipmentDataSource source, CancellationToken token)
        where TException : Exception
    {
        await Assert.ThrowsAnyAsync<TException>(() => source.ListEquipmentAsync(token));
        await Assert.ThrowsAnyAsync<TException>(() => source.GetStatusAsync(KnownId, token));
        await Assert.ThrowsAnyAsync<TException>(() => source.GetActiveAlarmsAsync(cancellationToken: token));
        await Assert.ThrowsAnyAsync<TException>(() => source.GetEventHistoryAsync(new(KnownId, HistoryStart, HistoryEnd), token));
    }
}
