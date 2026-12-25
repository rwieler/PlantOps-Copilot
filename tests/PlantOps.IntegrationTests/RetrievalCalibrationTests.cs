using Microsoft.Data.Sqlite;
using OllamaSharp;
using PlantOps.Rag;
using PlantOps.Storage;

namespace PlantOps.IntegrationTests;

/// <summary>
/// Measures the real embedding model against the real manuals. Skipped unless PLANTOPS_OLLAMA_TESTS
/// is 1, because it needs Ollama. Results are in <c>docs/retrieval.md</c>. These questions are only
/// for choosing the threshold and must not be reused in the evals.
/// </summary>
public class RetrievalCalibrationTests(ITestOutputHelper output)
{
    private static readonly (string Query, string Document)[] Covered =
    [
        ("Bottles are not getting enough liquid", "filler.md"),
        ("How do I swap the filter element of the filler?", "filler.md"),
        ("The filler says there are no bottles arriving", "filler.md"),
        ("The belt motor is drawing too much current", "infeed-conveyor.md"),
        ("How to remove broken glass from the conveyor safely", "infeed-conveyor.md"),
        ("Rattling noise from the rinser pump", "rinser.md"),
        ("What makes bubbles form at the pump inlet?", "rinser.md"),
        ("Some caps are too loose and others too tight", "capper.md"),
        ("Labels are placed crooked on the bottle", "labeler.md"),
        ("What can I use to clean the optical sensor?", "labeler.md"),
        ("The gripper drops bottles from the pallet layer", "depalletizer.md"),
        ("Cardboard cases do not stay closed", "packer.md"),
        ("One machine stopped and now the others are waiting, which one is guilty?", "alarm-guide.md"),
        ("How serious is a Medium alarm?", "alarm-guide.md"),
    ];

    private static readonly string[] Unrelated =
    [
        "What is the capital of Australia?",
        "Write a poem about the sea",
        "How do I reset my email password?",
        "Best recipe for chocolate cake",
        "Who won the football match yesterday?",
        "What will the weather be like tomorrow?",
        "How do I file my income tax return?",
        "Recommend a good science fiction novel",
    ];

    private static readonly string[] RelatedButNotCovered =
    [
        "How much does a new torque clutch cost?",
        "Who is the supplier of the filler valves?",
        "What is the warranty period of the labeler?",
        "What is the IP address of the rinser controller?",
        "How many people work on the night shift?",
        "How do I connect the packer to the ERP system?",
    ];

    public static bool Enabled => Environment.GetEnvironmentVariable("PLANTOPS_OLLAMA_TESTS") == "1";

    [Fact(Skip = "Needs Ollama. Set PLANTOPS_OLLAMA_TESTS=1 to run it.", SkipUnless = nameof(Enabled))]
    public async Task Threshold_separates_covered_from_unrelated_questions()
    {
        var directory = Directory.CreateTempSubdirectory("plantops-").FullName;
        try
        {
            using var http = new HttpClient { BaseAddress = new("http://localhost:11434"), Timeout = TimeSpan.FromSeconds(60) };
            using var client = new OllamaApiClient(http, EmbeddingProfile.NomicEmbedText.Model);
            using var search = new ManualSearch(
                ManualChunker.LoadDirectory(Path.Combine(AppContext.BaseDirectory, "manuals")),
                client,
                EmbeddingProfile.NomicEmbedText with { MinScore = -1 },
                new SqliteManualIndexStore(PlantDatabase.Open(Path.Combine(directory, "test.db"))),
                new InMemoryCosineIndex());

            var firstHits = 0;
            var topThreeHits = 0;
            var lowestCovered = 1.0;
            foreach (var (query, document) in Covered)
            {
                var results = await SearchAsync(search, query, "covered");
                firstHits += results[0].Document == document ? 1 : 0;
                topThreeHits += results.Any(r => r.Document == document) ? 1 : 0;
                lowestCovered = Math.Min(lowestCovered, results[0].Score);
            }

            var highestUnrelated = -1.0;
            foreach (var query in Unrelated)
            {
                highestUnrelated = Math.Max(highestUnrelated, (await SearchAsync(search, query, "unrelated"))[0].Score);
            }

            foreach (var query in RelatedButNotCovered)
            {
                await SearchAsync(search, query, "not covered");
            }

            output.WriteLine($"first {firstHits}/{Covered.Length}, top three {topThreeHits}/{Covered.Length}");
            output.WriteLine($"lowest covered {lowestCovered}, highest unrelated {highestUnrelated}");
            Assert.Equal(Covered.Length, topThreeHits);
            Assert.InRange(EmbeddingProfile.NomicEmbedText.MinScore, highestUnrelated, lowestCovered);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }

    private async Task<IReadOnlyList<Domain.ManualPassage>> SearchAsync(ManualSearch search, string query, string group)
    {
        var results = await search.SearchAsync(query, 3, TestContext.Current.CancellationToken);
        output.WriteLine($"{group,-11} {results[0].Score:F3} {results[0].Document} / {results[0].Section} <- {query}");
        return results;
    }
}
