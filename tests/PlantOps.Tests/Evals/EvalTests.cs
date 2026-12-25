using PlantOps.Agent;
using PlantOps.Evals;
using PlantOps.Rag;
using PlantOps.Simulator;

namespace PlantOps.Tests.Evals;

public class EvalTests
{
    private static readonly IReadOnlyList<EvalQuestion> Questions = EvalQuestion.Load(EvalQuestion.DefaultPath);

    private static readonly EvalQuestion Cause = new("cause", "s", "Why?", CauseId: "clogged-product-filter", Documents: ["filler.md"]);
    private static readonly EvalQuestion Fact = new("fact", "s", "What?", Facts: [["22"], ["N", "newton"]]);
    private static readonly EvalQuestion Unknown = new("unknown", "s", "Price?");

    [Fact]
    public void There_are_twenty_questions_and_four_have_no_answer()
    {
        Assert.Equal(20, Questions.Select(q => q.Id).Distinct().Count());
        Assert.Equal(20, Questions.Count);
        Assert.Equal(4, Questions.Count(q => q.MustRefuse));
        Assert.All(Questions, q => Assert.Equal(q.MustRefuse, q.Id.StartsWith("unknown", StringComparison.Ordinal)));
    }

    [Fact]
    public void Expected_causes_are_the_ones_of_the_simulator()
    {
        var truth = ScenarioCatalog.All.ToDictionary(s => s.Id, s => s.GroundTruth.CauseId);

        Assert.All(Questions, q => Assert.Contains(q.Scenario, truth));
        Assert.All(Questions.Where(q => q.CauseId is not null), q => Assert.Equal(truth[q.Scenario], q.CauseId));
        Assert.Equal(truth.Values.Order(), Scorer.CauseWords.Keys.Order());
    }

    [Fact]
    public void Expected_documents_exist()
    {
        var manuals = ManualChunker.LoadDirectory(Path.Combine(AppContext.BaseDirectory, "manuals")).ToLookup(c => c.Document);

        Assert.All(Questions.SelectMany(q => q.Documents ?? []), d => Assert.True(manuals.Contains(d)));
    }

    [Theory]
    [InlineData("The product filter is clogged.", "filler.md", true, true)]
    [InlineData("A CLOGGED FILTER stopped it.", "capper.md", true, false)]
    [InlineData("The setpoint is wrong.", "filler.md", false, true)]
    [InlineData("The filter was checked.", "filler.md", false, true)]
    public void Cause_and_source_are_scored_separately(string diagnosis, string document, bool cause, bool source) =>
        Assert.Equal(new Score(cause, null, source, true), Scorer.Score(Cause, Answer(true, diagnosis, document)));

    [Fact]
    public void Fact_needs_a_word_of_every_group()
    {
        Assert.True(Scorer.Score(Fact, Answer(true, "Set it to 22 newton")).Fact);
        Assert.False(Scorer.Score(Fact, Answer(true, "Set it to 22")).Fact);
        Assert.Null(Scorer.Score(Fact, Answer(true, "22 N")).Source);
    }

    [Fact]
    public void Refusal_is_right_only_when_there_is_no_answer()
    {
        Assert.Equal(new Score(null, null, null, true), Scorer.Score(Unknown, Answer(false, "I don't know")));
        Assert.False(Scorer.Score(Unknown, Answer(true, "It costs 10")).Refusal);
        Assert.Equal(new Score(false, null, false, false), Scorer.Score(Cause, Answer(false, "I don't know")));
    }

    [Fact]
    public void Failure_is_never_a_success()
    {
        Assert.Equal(new Score(false, null, false, false), Scorer.Score(Cause, null));
        Assert.Equal(new Score(null, null, null, false), Scorer.Score(Unknown, null));
    }

    [Fact]
    public void Run_is_resumed_only_for_the_same_model_and_version()
    {
        var path = Path.GetTempFileName();
        try
        {
            var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var result = new EvalResult("cause", "Why?", new(true, null, true, true), 1.5, Answer(true, "x", "filler.md"), null);
            new EvalRun("m", "v1", now, [result]).Save(path);

            var resumed = EvalRun.Resume(path, "m", "v1", now.AddDays(1));
            Assert.Equal(now, resumed.StartedAt);
            Assert.Equal("filler.md", Assert.Single(resumed.Results).Answer!.Sources[0].Document);
            Assert.Empty(EvalRun.Resume(path, "m", "v2", now).Results);
            Assert.Empty(EvalRun.Resume(path, "other", "v1", now).Results);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Report_counts_only_what_applies()
    {
        var report = Report.Write(new("m", "v", DateTimeOffset.UnixEpoch,
        [
            new("cause-1", "Why?", new(true, null, false, true), 10, null, null),
            new("fact-1", "What?", new(null, false, null, false), 30, null, "timeout"),
            new("unknown-1", "Price?", new(null, null, null, true), 20, null, null),
        ]));

        Assert.Contains("| Correct cause | 1 of 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| Correct fact | 0 of 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| Correct source | 0 of 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| Correct refusal | 1 of 1 |", report, StringComparison.Ordinal);
        Assert.Contains("data has the answer | 1 of 2 |", report, StringComparison.Ordinal);
        Assert.Contains("| Failed with an error | 1 of 3 |", report, StringComparison.Ordinal);
        Assert.Contains("| Median time per question | 20 s |", report, StringComparison.Ordinal);
    }

    private static Answer Answer(bool answered, string diagnosis, params string[] documents) => new(
        answered, diagnosis, [], [.. documents.Select(d => new Source(d, "S"))], Confidence.Medium, "", "", [], []);
}
