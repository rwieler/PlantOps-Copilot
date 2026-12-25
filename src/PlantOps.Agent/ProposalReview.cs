using PlantOps.Domain;

namespace PlantOps.Agent;

/// <summary>The human side of the workflow: shows proposals and asks for a decision.</summary>
/// <param name="interactive">
/// Whether a person is at the terminal. Without one, decisions are refused, so that a script or
/// another agent cannot simply pipe in the confirmation.
/// </param>
public sealed class ProposalReview(
    IProposalReviewer reviewer, TextReader input, TextWriter output, bool interactive, string userName)
{
    public async Task<int> ListAsync(bool all, CancellationToken cancellationToken = default)
    {
        var proposals = await reviewer.ListAsync(all ? null : ProposalStatus.Pending, cancellationToken);
        foreach (var proposal in proposals)
        {
            await WriteAsync(proposal);
        }

        if (proposals.Count == 0)
        {
            await output.WriteLineAsync("No proposals.");
        }

        return 0;
    }

    public async Task<int> DecideAsync(long id, ProposalStatus decision, CancellationToken cancellationToken = default)
    {
        if (!interactive)
        {
            await output.WriteLineAsync("A person must decide in an interactive terminal. Nothing was changed.");
            return 1;
        }

        var proposal = await reviewer.GetAsync(id, cancellationToken);
        if (proposal is not { Status: ProposalStatus.Pending })
        {
            await output.WriteLineAsync(proposal is null
                ? $"Proposal #{id} does not exist."
                : $"Proposal #{id} was already decided: {proposal.Status}.");
            return 1;
        }

        await WriteAsync(proposal);
        var verb = decision == ProposalStatus.Approved ? "approve" : "reject";
        await output.WriteAsync($"This only records your decision. Type '{verb} {id}' to confirm: ");
        if (await input.ReadLineAsync(cancellationToken) is not { } reply || reply.Trim() != $"{verb} {id}")
        {
            await output.WriteLineAsync("Not confirmed. Nothing was changed.");
            return 1;
        }

        if (!await reviewer.DecideAsync(id, decision, userName, cancellationToken))
        {
            await output.WriteLineAsync($"Proposal #{id} was decided by someone else in the meantime.");
            return 1;
        }

        await output.WriteLineAsync($"Proposal #{id}: {decision}. Nothing was executed.");
        return 0;
    }

    private async Task WriteAsync(ActionProposal proposal)
    {
        await output.WriteLineAsync($"#{proposal.Id} [{proposal.Status}] {proposal.EquipmentId} ({proposal.CreatedAt:yyyy-MM-dd HH:mm} UTC)");
        await output.WriteLineAsync($"  Action: {Terminal.Safe(proposal.Action)}");
        await output.WriteLineAsync($"  Why:    {Terminal.Safe(proposal.Justification)}");
    }
}
