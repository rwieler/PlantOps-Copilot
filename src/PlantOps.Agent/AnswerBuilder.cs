namespace PlantOps.Agent;

/// <summary>
/// Applies in code the rules that a prompt cannot guarantee: citations must exist, and an answer
/// without evidence becomes "I don't know".
/// </summary>
public static class AnswerBuilder
{
    public const string DoNotKnow = "I don't know. The plant data and the manuals do not contain enough evidence to answer.";

    /// <summary>The result when the model gathered no evidence at all.</summary>
    public static Answer WithoutEvidence(EvidenceLog log) =>
        Refuse(log, "No evidence was collected.", "Ask about the equipment, alarms or manuals of the line.", Failures(log));

    public static Answer Build(ReportDraft draft, EvidenceLog log)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(log);

        var known = log.Items.ToDictionary(i => i.Ref);
        var facts = draft.Evidence
            .Where(f => known.ContainsKey(Normalize(f.Ref)))
            .Select(f => (Text: f.Fact, Item: known[Normalize(f.Ref)]))
            .ToList();
        var cited = draft.Sources.Select(Normalize).Where(known.ContainsKey).Select(r => known[r]);
        var sources = facts.Select(f => f.Item).Concat(cited)
            .Where(i => i.Document is not null)
            .Select(i => new Source(i.Document!, i.Section!))
            .Distinct()
            .ToList();

        var warnings = Failures(log);
        var invented = draft.Evidence.Select(f => f.Ref).Concat(draft.Sources).Distinct()
            .Count(r => !known.ContainsKey(Normalize(r)));
        if (invented > 0)
        {
            warnings.Add($"{invented} citation(s) did not match any tool result and were removed.");
        }

        if (!draft.Answered || facts.Count == 0)
        {
            return Refuse(log, draft.Uncertainty, draft.NextStep, warnings);
        }

        // Without a manual behind it, a diagnosis is only an interpretation of the readings.
        var confidence = sources.Count == 0 && draft.Confidence == Confidence.High ? Confidence.Medium : draft.Confidence;
        return new(
            true,
            draft.Diagnosis,
            [.. facts.Select(f => new Fact(f.Text, f.Item.Origin))],
            sources,
            confidence,
            draft.Uncertainty,
            draft.NextStep,
            log.ProposalIds,
            warnings);
    }

    private static Answer Refuse(EvidenceLog log, string uncertainty, string nextStep, IReadOnlyList<string> warnings) =>
        new(false, DoNotKnow, [], [], Confidence.Low, uncertainty, nextStep, log.ProposalIds, warnings);

    private static List<string> Failures(EvidenceLog log) => [.. log.Failures.Distinct()];

    // Small models write "[E1]" or "e1" for E1.
    private static string Normalize(string reference) => reference.Trim(' ', '[', ']', '(', ')', '.').ToUpperInvariant();
}
