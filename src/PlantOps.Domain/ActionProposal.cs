using System.Globalization;

namespace PlantOps.Domain;

public enum ProposalStatus
{
    Pending = 1,
    Approved,
    Rejected,
}

/// <summary>A validated suggestion that has not been stored yet.</summary>
public sealed record ProposalDraft
{
    public const int MaxActionLength = 300;
    public const int MaxJustificationLength = 2000;

    public ProposalDraft(EquipmentId equipmentId, string action, string justification)
    {
        ArgumentNullException.ThrowIfNull(equipmentId);

        EquipmentId = equipmentId;
        Action = Validate(action, MaxActionLength, nameof(action));
        Justification = Validate(justification, MaxJustificationLength, nameof(justification));
    }

    public EquipmentId EquipmentId { get; }

    public string Action { get; }

    public string Justification { get; }

    private static string Validate(string? text, int maxLength, string name)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ArgumentException("Text is required.", name);
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Text is longer than {maxLength} characters.", name);
        }

        // A person approves this text in a terminal. Escape sequences or bidirectional overrides
        // could make it look different from what is stored.
        if (trimmed.Any(IsInvisible))
        {
            throw new ArgumentException("Text must be a single line without control or formatting characters.", name);
        }

        return trimmed;
    }

    private static bool IsInvisible(char c) => CharUnicodeInfo.GetUnicodeCategory(c)
        is UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator;
}

/// <summary>A stored proposal. Whatever its status, nothing in this system executes it.</summary>
public sealed record ActionProposal(
    long Id,
    EquipmentId EquipmentId,
    string Action,
    string Justification,
    ProposalStatus Status,
    DateTimeOffset CreatedAt);

/// <summary>
/// Stores proposals as pending. It deliberately has no way to approve them: that belongs to a
/// separate interface that the MCP server never receives.
/// </summary>
public interface IProposalRecorder
{
    Task<ActionProposal> RecordAsync(ProposalDraft draft, CancellationToken cancellationToken = default);
}

/// <summary>
/// Lets a person decide on proposals. Only the CLI and the local web page may use it: it must never be registered in the
/// MCP server or offered to a model. Approving changes the status and nothing else.
/// </summary>
public interface IProposalReviewer
{
    /// <summary>Lists proposals, oldest first.</summary>
    Task<IReadOnlyList<ActionProposal>> ListAsync(
        ProposalStatus? status = null, CancellationToken cancellationToken = default);

    Task<ActionProposal?> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approves or rejects a pending proposal. Returns false when it does not exist or was already
    /// decided, so a decision can never be changed.
    /// </summary>
    Task<bool> DecideAsync(
        long id, ProposalStatus decision, string decidedBy, CancellationToken cancellationToken = default);
}
