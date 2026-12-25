using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using PlantOps.Domain;
using PlantOps.McpServer;

namespace PlantOps.Tests.McpServer;

public class ToolCallAuditorTests
{
    private static readonly CallToolRequestParams Request = new() { Name = "some_tool" };

    [Fact]
    public async Task Tool_does_not_run_when_the_start_cannot_be_recorded()
    {
        var ran = false;
        var auditor = Create(new FakeAudit { FailOnBegin = true });

        await Assert.ThrowsAsync<IOException>(async () => await auditor.RunAsync(
            Request,
            _ =>
            {
                ran = true;
                return ValueTask.FromResult(new CallToolResult());
            },
            CancellationToken.None));

        Assert.False(ran);
    }

    [Fact]
    public async Task Result_is_returned_when_only_the_outcome_cannot_be_recorded()
    {
        var expected = new CallToolResult();

        var result = await Create(new FakeAudit { FailOnComplete = true })
            .RunAsync(Request, _ => ValueTask.FromResult(expected), CancellationToken.None);

        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Error_result_is_recorded_as_failed()
    {
        var audit = new FakeAudit();
        var error = new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = "nope" }] };

        await Create(audit).RunAsync(Request, _ => ValueTask.FromResult(error), CancellationToken.None);

        Assert.Equal((ToolCallOutcome.Failed, "nope"), audit.Completed);
    }

    [Fact]
    public async Task Cancelled_call_is_recorded_and_rethrown()
    {
        var audit = new FakeAudit();
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Create(audit).RunAsync(
            Request,
            async token =>
            {
                await cancellation.CancelAsync();
                token.ThrowIfCancellationRequested();
                return new CallToolResult();
            },
            cancellation.Token));

        Assert.Equal((ToolCallOutcome.Cancelled, null), audit.Completed);
    }

    private static ToolCallAuditor Create(FakeAudit audit) => new(audit, NullLogger<ToolCallAuditor>.Instance);

    private sealed class FakeAudit : IToolCallAudit
    {
        public bool FailOnBegin { get; init; }

        public bool FailOnComplete { get; init; }

        public (ToolCallOutcome Outcome, string? Error)? Completed { get; private set; }

        public Task<long> BeginAsync(string toolName, string arguments, CancellationToken cancellationToken) =>
            FailOnBegin ? throw new IOException("disk full") : Task.FromResult(1L);

        public Task CompleteAsync(
            long id, ToolCallOutcome outcome, TimeSpan duration, string? errorMessage, CancellationToken cancellationToken)
        {
            if (FailOnComplete)
            {
                throw new IOException("disk full");
            }

            Completed = (outcome, errorMessage);
            return Task.CompletedTask;
        }
    }
}
