namespace PlantOps.Domain;

public enum ToolCallOutcome
{
    /// <summary>The call began and its end was not recorded, for example after a crash.</summary>
    Started = 1,
    Succeeded,
    Failed,
    Cancelled,
}

/// <summary>
/// Audit trail of tool calls. The start is written before the tool runs, so a call can never have
/// an effect without leaving a trace.
/// </summary>
public interface IToolCallAudit
{
    /// <summary>Records the start of a call and returns its audit id.</summary>
    Task<long> BeginAsync(string toolName, string arguments, CancellationToken cancellationToken = default);

    Task CompleteAsync(
        long id,
        ToolCallOutcome outcome,
        TimeSpan duration,
        string? errorMessage = null,
        CancellationToken cancellationToken = default);
}
