using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using PlantOps.Domain;

namespace PlantOps.McpServer;

/// <summary>
/// Records every tool call, including unknown tools and rejected input. If the start cannot be
/// recorded, the tool does not run.
/// </summary>
public sealed partial class ToolCallAuditor(IToolCallAudit audit, ILogger<ToolCallAuditor> logger)
{
    public async ValueTask<CallToolResult> RunAsync(
        CallToolRequestParams request,
        Func<CancellationToken, ValueTask<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(next);

        var arguments = request.Arguments is null ? "{}" : JsonSerializer.Serialize(request.Arguments);
        var id = await audit.BeginAsync(request.Name, arguments, cancellationToken);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var result = await next(cancellationToken);
            var failed = result.IsError is true;
            await CompleteAsync(
                id,
                failed ? ToolCallOutcome.Failed : ToolCallOutcome.Succeeded,
                start,
                failed ? result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text : null);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CompleteAsync(id, ToolCallOutcome.Cancelled, start, null);
            throw;
        }
        catch (Exception ex)
        {
            await CompleteAsync(id, ToolCallOutcome.Failed, start, $"{ex.GetType().Name}: {ex.Message}");
            throw;
        }
    }

    // The tool has already run, so a failure here must not hide its result: the entry stays as Started.
    private async Task CompleteAsync(long id, ToolCallOutcome outcome, long start, string? error)
    {
        try
        {
            // Not cancellable: a cancelled call must still be recorded.
            await audit.CompleteAsync(id, outcome, Stopwatch.GetElapsedTime(start), error, CancellationToken.None);
        }
#pragma warning disable CA1031 // Any storage failure is handled the same way.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogOutcomeNotRecorded(ex, id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not record the outcome of audited call {AuditId}")]
    private partial void LogOutcomeNotRecorded(Exception exception, long auditId);
}
