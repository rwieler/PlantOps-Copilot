using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlantOps.Evals;

/// <summary>A question with the answer it should get.</summary>
/// <param name="CauseId">The known cause, for questions about a failure.</param>
/// <param name="Facts">Groups of accepted words, for other questions. The answer needs one word of each group.</param>
/// <param name="Documents">Manuals that contain the answer. Citing one of them is enough.</param>
public sealed record EvalQuestion(
    string Id,
    string Scenario,
    string Question,
    string? CauseId = null,
    IReadOnlyList<IReadOnlyList<string>>? Facts = null,
    IReadOnlyList<string>? Documents = null)
{
    /// <summary>The data does not contain the answer, so the agent must say that it does not know.</summary>
    [JsonIgnore]
    public bool MustRefuse => CauseId is null && Facts is null;

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "questions.json");

    public static IReadOnlyList<EvalQuestion> Load(string path) =>
        JsonSerializer.Deserialize<IReadOnlyList<EvalQuestion>>(File.ReadAllText(path), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("No questions found.");
}
