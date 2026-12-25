using PlantOps.Domain;

namespace PlantOps.Agent;

/// <summary>
/// The words a person types to decide on a proposal. They contain the action and the number, so a
/// hurried Enter or click cannot approve anything, nor approve the wrong proposal.
/// </summary>
public static class DecisionConfirmation
{
    public static string Phrase(long id, ProposalStatus decision) => decision switch
    {
        ProposalStatus.Approved => $"approve {id}",
        ProposalStatus.Rejected => $"reject {id}",
        _ => throw new ArgumentOutOfRangeException(nameof(decision)),
    };

    public static bool Matches(string? typed, long id, ProposalStatus decision) => typed?.Trim() == Phrase(id, decision);
}
