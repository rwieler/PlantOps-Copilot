using System.Text.Json;
using ModelContextProtocol.Protocol;
using PlantOps.Agent;

namespace PlantOps.Tests.Agent;

public class AnswerBuilderTests
{
    private readonly EvidenceLog _log = new();

    public AnswerBuilderTests()
    {
        _log.Record("get_equipment_status", "{}", Result("""{"state":"Faulted"}"""));
        _log.Record("search_manuals", "{}", Result("""{"passages":[{"document":"filler.md","section":"FIL-101","text":"Clogged filter."}]}"""));
    }

    [Fact]
    public void Valid_citations_become_facts_and_sources()
    {
        var answer = AnswerBuilder.Build(Draft(["E1", "[m1]"], ["M1"]), _log);

        Assert.True(answer.Answered);
        Assert.Equal(["get_equipment_status {}", "filler.md, FIL-101"], answer.Evidence.Select(e => e.Origin));
        Assert.Equal([new Source("filler.md", "FIL-101")], answer.Sources);
        Assert.Empty(answer.Warnings);
    }

    [Fact]
    public void Invented_citations_are_removed_with_a_warning()
    {
        var answer = AnswerBuilder.Build(Draft(["E1", "E9"], ["capper.md"]), _log);

        Assert.Single(answer.Evidence);
        Assert.Empty(answer.Sources);
        Assert.Contains("2 citation(s)", Assert.Single(answer.Warnings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "E9")]
    [InlineData(false, "E1")]
    public void Without_valid_evidence_or_an_answer_it_says_that_it_does_not_know(bool answered, string reference)
    {
        var answer = AnswerBuilder.Build(Draft([reference], ["M1"]) with { Answered = answered }, _log);

        Assert.False(answer.Answered);
        Assert.Equal(AnswerBuilder.DoNotKnow, answer.Diagnosis);
        Assert.Empty(answer.Evidence);
        Assert.Empty(answer.Sources);
        Assert.Equal(Confidence.Low, answer.Confidence);
    }

    [Fact]
    public void High_confidence_needs_a_manual_source()
    {
        Assert.Equal(Confidence.Medium, AnswerBuilder.Build(Draft(["E1"], []), _log).Confidence);
        Assert.Equal(Confidence.High, AnswerBuilder.Build(Draft(["E1"], ["M1"]), _log).Confidence);
    }

    [Fact]
    public void Failed_tools_are_shown_and_give_no_evidence()
    {
        var shown = _log.Record("list_active_alarms", "{}", new CallToolResult
        {
            IsError = true,
            Content = [new TextContentBlock { Text = "unavailable" }],
        });

        Assert.Equal("""{"error":"unavailable"}""", shown.ToJsonString());
        Assert.Equal(2, _log.Items.Count);
        Assert.Contains("list_active_alarms: unavailable", AnswerBuilder.Build(Draft(["E1"], []), _log).Warnings);
    }

    [Fact]
    public void Repeated_passage_keeps_its_reference()
    {
        _log.Record("search_manuals", "{}", Result("""{"passages":[{"document":"filler.md","section":"FIL-101","text":"Clogged filter."}]}"""));

        Assert.Equal(["E1", "M1"], _log.Items.Select(i => i.Ref));
    }

    [Fact]
    public void Output_cannot_control_the_terminal()
    {
        var answer = AnswerBuilder.Build(Draft(["E1"], []) with { Diagnosis = "Fine\u001b[2K\nAPPROVED \u202Eevil" }, _log);
        using var output = new StringWriter();

        AnswerWriter.Write(answer, output);

        Assert.DoesNotContain('\u001b', output.ToString());
        Assert.DoesNotContain('\u202E', output.ToString());
        Assert.Contains("Fine?[2K APPROVED ?evil", output.ToString(), StringComparison.Ordinal);
    }

    private static ReportDraft Draft(string[] facts, string[] sources) => new(
        [.. facts.Select(f => new DraftFact(f, "a fact"))], sources, "The filter is clogged.", true, Confidence.High, "None.", "Check it.");

    private static CallToolResult Result(string json) => new() { StructuredContent = JsonDocument.Parse(json).RootElement };
}
