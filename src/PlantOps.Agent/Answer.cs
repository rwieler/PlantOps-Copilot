using System.ComponentModel;

namespace PlantOps.Agent;

public enum Confidence
{
    Low = 1,
    Medium,
    High,
}

/// <summary>What the model writes. Nothing here is trusted until <see cref="AnswerBuilder"/> checks it.</summary>
/// <remarks>
/// The order matters: the model writes the fields in sequence, so the facts come before the conclusion.
/// </remarks>
public sealed record ReportDraft(
    [property: Description("The facts that support the answer.")] IReadOnlyList<DraftFact> Evidence,
    [property: Description("Refs of the manual passages used, such as M1.")] IReadOnlyList<string> Sources,
    [property: Description("The answer in one to three sentences.")] string Diagnosis,
    [property: Description("True only if the evidence contains the answer to the question.")] bool Answered,
    Confidence Confidence,
    [property: Description("What is not known or could change the answer.")] string Uncertainty,
    [property: Description("The next check or action for the operator.")] string NextStep);

public sealed record DraftFact(
    [property: Description("Ref of the evidence that contains the fact, such as E1 or M1.")] string Ref,
    [property: Description("The fact, with its values.")] string Fact);

public sealed record Fact(string Text, string Origin);

public sealed record Source(string Document, string Section);

/// <summary>The checked answer shown to the operator.</summary>
/// <param name="Answered">False when the system does not know.</param>
/// <param name="ProposalIds">Proposals recorded during the investigation, still pending.</param>
/// <param name="Warnings">Problems the operator should know about, such as discarded citations.</param>
public sealed record Answer(
    bool Answered,
    string Diagnosis,
    IReadOnlyList<Fact> Evidence,
    IReadOnlyList<Source> Sources,
    Confidence Confidence,
    string Uncertainty,
    string NextStep,
    IReadOnlyList<long> ProposalIds,
    IReadOnlyList<string> Warnings);
