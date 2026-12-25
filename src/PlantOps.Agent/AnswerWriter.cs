namespace PlantOps.Agent;

public static class AnswerWriter
{
    public static void Write(Answer answer, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(output);

        Section("Diagnosis", [answer.Diagnosis]);
        Section("Evidence", answer.Evidence.Select(e => $"- {e.Text} [{e.Origin}]"));
        Section("Sources", answer.Sources.Select(s => $"- {s.Document}, section \"{s.Section}\""));
        Section("Uncertainty", [$"Confidence: {answer.Confidence}. {answer.Uncertainty}"]);
        Section("Next step", [answer.NextStep]);
        Section("Pending proposals", answer.ProposalIds.Select(id => $"- #{id}: review it with 'proposals approve {id}' or 'proposals reject {id}'"));
        Section("Warnings", answer.Warnings.Select(w => $"- {w}"));

        void Section(string title, IEnumerable<string> lines)
        {
            var text = lines.Select(Terminal.Safe).ToList();
            if (text.Count == 0)
            {
                return;
            }

            output.WriteLine(title.ToUpperInvariant());
            text.ForEach(output.WriteLine);
            output.WriteLine();
        }
    }
}
