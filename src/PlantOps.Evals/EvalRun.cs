using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using PlantOps.Agent;

namespace PlantOps.Evals;

/// <param name="Answer">Null when the investigation failed; see <paramref name="Error"/>.</param>
public sealed record EvalResult(
    string QuestionId, string Question, Score Score, double Seconds, Answer? Answer, string? Error);

/// <summary>The results of one model. Saved after every question, so a long run can be resumed.</summary>
/// <param name="Version">Identifies the questions and the agent build. Results of different versions are never mixed.</param>
public sealed record EvalRun(string Model, string Version, DateTimeOffset StartedAt, IReadOnlyList<EvalResult> Results)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>A hash of everything that can change an answer: the agent, the server, the manuals and the questions.</summary>
    public static string CurrentVersion(string directory)
    {
        var files = Directory.EnumerateFiles(directory, "PlantOps.*.dll")
            .Where(f => !Path.GetFileName(f).Contains("Evals", StringComparison.Ordinal) && !Path.GetFileName(f).Contains("Tests", StringComparison.Ordinal))
            .Append(Path.Combine(directory, "plantops.dll"))
            .Append(Path.Combine(directory, "questions.json"))
            .Concat(Directory.EnumerateFiles(Path.Combine(directory, "manuals")))
            .Order(StringComparer.OrdinalIgnoreCase);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files)
        {
            hash.AppendData(File.ReadAllBytes(file));
        }

        return Convert.ToHexString(hash.GetHashAndReset())[..12];
    }

    /// <summary>Continues a saved run of the same version, or starts a new one.</summary>
    public static EvalRun Resume(string path, string model, string version, DateTimeOffset now) =>
        File.Exists(path)
        && JsonSerializer.Deserialize<EvalRun>(File.ReadAllText(path), Options) is { } saved
        && saved.Model == model
        && saved.Version == version
            ? saved
            : new(model, version, now, []);

    public void Save(string path)
    {
        // Written aside and then moved, so that stopping the program cannot leave half a file.
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options) + "\n");
        File.Move(temporary, path, overwrite: true);
    }
}
