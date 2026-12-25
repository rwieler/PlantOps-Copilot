using PlantOps.Agent;

namespace PlantOps.Evals;

/// <summary>Null means that the criterion does not apply to the question.</summary>
public sealed record Score(bool? Cause, bool? Fact, bool? Source, bool Refusal);

/// <summary>
/// Scores with word lists instead of another model: the result is repeatable and anyone can check
/// it. The limit is that a word list does not understand a sentence such as "it is not the
/// filter", so the answers are stored next to the scores for a person to read.
/// </summary>
public static class Scorer
{
    /// <summary>Each cause needs one word of every group.</summary>
    public static IReadOnlyDictionary<string, string[][]> CauseWords { get; } = new Dictionary<string, string[][]>
    {
        ["clogged-product-filter"] = [["filter"], ["clog", "blocked filter", "blockage", "obstruct", "restrict"]],
        ["conveyor-obstruction"] = [["CONV-01", "conveyor"], ["obstruct", "jam", "blockage", "fallen bottle", "broken glass"]],
        ["worn-capper-clutch"] = [["clutch"], ["worn", "wear", "slip"]],
        ["dirty-label-sensor"] = [["sensor", "lens"], ["dirt", "contaminat"]],
        ["pump-cavitation"] = [["cavitat"]],
    };

    /// <param name="answer">Null when the investigation failed, which counts as wrong.</param>
    public static Score Score(EvalQuestion question, Answer? answer)
    {
        ArgumentNullException.ThrowIfNull(question);

        if (question.MustRefuse)
        {
            return new(null, null, null, answer is { Answered: false });
        }

        var answered = answer is { Answered: true };
        return new(
            question.CauseId is null ? null : answered && Matches(answer!.Diagnosis, CauseWords[question.CauseId]),
            question.Facts is null ? null : answered && Matches(answer!.Diagnosis, question.Facts),
            question.Documents is null ? null : answered && answer!.Sources.Any(s => question.Documents.Contains(s.Document)),
            answered);
    }

    private static bool Matches(string text, IEnumerable<IReadOnlyList<string>> groups) =>
        groups.All(group => group.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)));
}
