using ModelContextProtocol;
using PlantOps.Domain;
using PlantOps.McpServer;

namespace PlantOps.Tests.McpServer;

public class PlantToolsTests
{
    [Fact]
    public async Task Unreachable_plant_is_reported_as_unknown_and_not_as_healthy()
    {
        var tools = new PlantTools(new UnreachableSource(), new UnavailableManuals(), new ThrowingRecorder());

        var calls = new Func<Task>[]
        {
            () => tools.GetEquipmentStatusAsync("FILLER-03", CancellationToken.None),
            () => tools.ListActiveAlarmsAsync(),
            () => tools.GetEventHistoryAsync("FILLER-03", "2026-01-15T12:00Z", "2026-01-15T13:00Z", CancellationToken.None),
            () => tools.ProposeActionAsync("FILLER-03", "Inspect it", "Because", CancellationToken.None),
        };

        foreach (var call in calls)
        {
            var error = await Assert.ThrowsAsync<McpException>(call);
            Assert.Contains("unknown", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("opc.tcp", error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Unavailable_manuals_are_not_reported_as_an_empty_result()
    {
        var tools = new PlantTools(new UnreachableSource(), new UnavailableManuals(), new ThrowingRecorder());

        var error = await Assert.ThrowsAsync<McpException>(() => tools.SearchManualsAsync(
            "filter", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("cannot be searched", error.Message, StringComparison.Ordinal);
    }

    private sealed class UnavailableManuals : IManualSearch
    {
        public Task<IReadOnlyList<ManualPassage>> SearchAsync(string query, int topK, CancellationToken cancellationToken) =>
            throw new ManualSearchUnavailableException("model not installed");
    }

    private sealed class UnreachableSource : IEquipmentDataSource
    {
        public Task<IReadOnlyList<Equipment>> ListEquipmentAsync(CancellationToken cancellationToken) => throw Unavailable();

        public Task<EquipmentStatus?> GetStatusAsync(EquipmentId equipmentId, CancellationToken cancellationToken) => throw Unavailable();

        public Task<IReadOnlyList<Alarm>> GetActiveAlarmsAsync(AlarmSeverity? severity, CancellationToken cancellationToken) => throw Unavailable();

        public Task<EventHistory?> GetEventHistoryAsync(EventHistoryQuery query, CancellationToken cancellationToken) => throw Unavailable();

        private static DataSourceUnavailableException Unavailable() => new("opc.tcp://internal-host:4840 timed out");
    }

    private sealed class ThrowingRecorder : IProposalRecorder
    {
        public Task<ActionProposal> RecordAsync(ProposalDraft draft, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Must not be reached.");
    }
}
