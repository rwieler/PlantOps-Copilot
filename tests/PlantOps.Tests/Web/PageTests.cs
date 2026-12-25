using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using PlantOps.Agent;
using PlantOps.Domain;
using PlantOps.Web;
using PlantOps.Web.Components;

namespace PlantOps.Tests.Web;

public sealed class PageTests : BunitContext
{
    private readonly FakeRunner _runner = new();
    private readonly FakeReviewer _reviewer = new();

    public PageTests()
    {
        Services.AddSingleton<IInvestigationRunner>(_runner);
        Services.AddSingleton<IProposalReviewer>(_reviewer);
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    [Fact]
    public void Line_shows_every_machine_with_its_state_in_words()
    {
        var page = Render<Home>();

        var machines = page.FindAll(".machine");
        Assert.Equal(7, machines.Count);
        var filler = machines.Single(m => m.TextContent.Contains("FILLER-03", StringComparison.Ordinal));
        Assert.Contains("Faulted", filler.TextContent, StringComparison.Ordinal);

        filler.Click();
        Assert.Contains("FIL-101", page.Find(".alarms").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Changing_the_scenario_changes_the_plant_and_the_question_uses_it()
    {
        var page = Render<Home>();

        page.Find("select").Change("rinser-low-pressure");

        Assert.Contains(page.FindAll(".state-faulted"), m => m.TextContent.Contains("RINSER-02", StringComparison.Ordinal));
        page.Find("form.ask").Submit();
        Assert.Equal("rinser-low-pressure", _runner.Scenario);
    }

    [Fact]
    public void Steps_appear_while_the_model_works_and_then_the_answer()
    {
        var page = Render<Home>();
        page.Find("form.ask").Submit();

        _runner.Step("""get_equipment_status {"equipmentId":"FILLER-03"}""");
        page.WaitForAssertion(() => Assert.Contains("Checking the status of FILLER-03", page.Find(".steps").TextContent, StringComparison.Ordinal));
        Assert.True(page.Find("select").HasAttribute("disabled"));

        _runner.Finish(Answer("<script>alert(1)</script> The filter\u202E is clogged"));
        page.WaitForAssertion(() => page.Find(".answer"));
        Assert.Empty(page.FindAll(".answer script"));
        Assert.DoesNotContain("\u202E", page.Find(".diagnosis").TextContent, StringComparison.Ordinal);
        Assert.Equal("manuals/filler.md#s-fil-101-low-fill", page.Find(".answer a").GetAttribute("href"));
        Assert.False(page.Find("select").HasAttribute("disabled"));
    }

    [Fact]
    public void Cancel_and_failures_are_explained()
    {
        var page = Render<Home>();
        page.Find("form.ask").Submit();
        page.FindAll("button").Single(b => b.TextContent == "Cancel").Click();
        page.WaitForAssertion(() => Assert.Equal("Cancelled.", page.Find("[role=alert]").TextContent));

        page.Find("form.ask").Submit();
        _runner.Fail(new InvestigationException("The model failed"));
        page.WaitForAssertion(() => Assert.Equal("The model failed", page.Find("[role=alert]").TextContent));
    }

    [Fact]
    public async Task Leaving_the_page_stops_the_investigation()
    {
        Render<Home>().Find("form.ask").Submit();

        await DisposeComponentsAsync();

        Assert.True(_runner.Token.IsCancellationRequested);
    }

    [Theory]
    [InlineData("Approve…", "approve 7", ProposalStatus.Approved)]
    [InlineData("Reject…", "reject 7", ProposalStatus.Rejected)]
    public void Decision_needs_the_typed_phrase(string button, string phrase, ProposalStatus expected)
    {
        _reviewer.Pending.Add(new(7, EquipmentId.Parse("FILLER-03"), "Clean it", "Because", ProposalStatus.Pending, DateTimeOffset.UnixEpoch));
        var page = Render<Proposals>();

        page.FindAll("button").Single(b => b.TextContent == button).Click();
        foreach (var wrong in new[] { "", "yes", phrase.Replace('7', '8'), expected == ProposalStatus.Approved ? "reject 7" : "approve 7" })
        {
            page.Find("input").Input(wrong);
            Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));

            // Sent anyway, as a changed page could do.
            page.Find("form").Submit();
            Assert.Empty(_reviewer.Decisions);
        }

        page.Find("input").Input(phrase);
        page.Find("form").Submit();

        Assert.Equal((7, expected, Environment.UserName), Assert.Single(_reviewer.Decisions));
        Assert.Contains("Nothing was executed", page.Find("[role=status]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("li"));
    }

    [Theory]
    [InlineData("""search_manuals {"query":"low fill","topK":3}""", "Searching the manuals for \"low fill\"")]
    [InlineData("get_equipment_status {}", "Checking the status of a machine")]
    [InlineData("get_equipment_status [1]", "Checking the status of a machine")]
    [InlineData("get_equipment_status not json", "Checking the status of a machine")]
    [InlineData("writing the report", "Writing the report")]
    [InlineData("", "")]
    public void Steps_are_described_in_words(string step, string expected) => Assert.Equal(expected, StepText.Describe(step));

    private static Answer Answer(string diagnosis) => new(
        true, diagnosis, [new("fact", "origin")], [new("filler.md", "FIL-101 Low fill")], Confidence.High, "u", "n", [], []);

    private sealed class FakeRunner : IInvestigationRunner
    {
        private TaskCompletionSource<Answer> _result = new();
        private Action<string>? _onStep;

        public string ModelName => "fake";

        public string? Scenario { get; private set; }

        public CancellationToken Token { get; private set; }

        public Task<Answer> RunAsync(string scenario, string question, Action<string> onStep, CancellationToken cancellationToken)
        {
            (Scenario, _onStep, Token, _result) = (scenario, onStep, cancellationToken, new());
            return _result.Task.WaitAsync(cancellationToken);
        }

        public void Step(string text) => _onStep!(text);

        public void Finish(Answer answer) => _result.SetResult(answer);

        public void Fail(Exception exception) => _result.SetException(exception);
    }

    private sealed class FakeReviewer : IProposalReviewer
    {
        public List<ActionProposal> Pending { get; } = [];

        public List<(long, ProposalStatus, string)> Decisions { get; } = [];

        public Task<IReadOnlyList<ActionProposal>> ListAsync(ProposalStatus? status = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ActionProposal>>([.. Pending]);

        public Task<ActionProposal?> GetAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Pending.Find(p => p.Id == id));

        public Task<bool> DecideAsync(long id, ProposalStatus decision, string decidedBy, CancellationToken cancellationToken = default)
        {
            Decisions.Add((id, decision, decidedBy));
            return Task.FromResult(Pending.RemoveAll(p => p.Id == id) == 1);
        }
    }
}
