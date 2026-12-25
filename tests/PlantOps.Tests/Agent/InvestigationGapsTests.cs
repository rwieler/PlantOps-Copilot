using System.Text.Json;
using ModelContextProtocol.Protocol;
using PlantOps.Agent;

namespace PlantOps.Tests.Agent;

public class InvestigationGapsTests
{
    private readonly EvidenceLog _log = new();

    [Fact]
    public void Starved_machine_leads_to_the_machine_that_feeds_it()
    {
        Status("CAPPER-04", "Starved", "FILLER-03");
        Assert.Contains("Get the status of FILLER-03", InvestigationGaps.Find("Why?", _log), StringComparison.Ordinal);

        Status("FILLER-03", "Starved", "CONV-01");
        Assert.Contains("Get the status of CONV-01", InvestigationGaps.Find("Why?", _log), StringComparison.Ordinal);

        Status("CONV-01", "Faulted", "RINSER-02");
        Assert.Contains("search_manuals", InvestigationGaps.Find("Why?", _log), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"passages":[]}""")]
    [InlineData("""{"passages":[{"document":"a.md","section":"S","text":"T"}]}""")]
    public void Nothing_is_missing_after_a_search_even_an_empty_one(string result)
    {
        Status("FILLER-03", "Faulted", "CONV-01");
        _log.Record("search_manuals", "{}", Result(result));

        Assert.Null(InvestigationGaps.Find("Why?", _log));
    }

    [Fact]
    public void Alarm_of_the_faulted_machine_must_be_looked_up()
    {
        Status("CONV-01", "Faulted", "RINSER-02");
        _log.Record("list_active_alarms", "{}", Result(
            """{"alarms":[{"equipmentId":"FILLER-03","code":"FIL-110"},{"equipmentId":"CONV-01","code":"CNV-201"}]}"""));
        _log.Record("search_manuals", """{"query":"FIL-110"}""", Result("""{"passages":[]}"""));
        Assert.Contains("Search the manuals for CNV-201", InvestigationGaps.Find("Why?", _log), StringComparison.Ordinal);

        _log.Record("search_manuals", """{"query":"CNV-201"}""", Result("""{"passages":[]}"""));
        Assert.Null(InvestigationGaps.Find("Why?", _log));
    }

    [Fact]
    public void Requested_proposal_must_be_recorded()
    {
        Status("FILLER-03", "Faulted", "CONV-01");
        _log.Record("search_manuals", "{}", Result("""{"passages":[]}"""));
        Assert.Contains("propose_action", InvestigationGaps.Find("Find the cause and propose an action.", _log), StringComparison.Ordinal);
        Assert.Null(InvestigationGaps.Find("What is the purpose of the filter?", _log));

        _log.Record("propose_action", "{}", Result("""{"proposalId":1}"""));
        Assert.Null(InvestigationGaps.Find("Find the cause and propose an action.", _log));
    }

    private void Status(string id, string state, string upstream) => _log.Record("get_equipment_status", "{}", Result(
        $$"""{"equipmentId":"{{id}}","state":"{{state}}","upstreamEquipmentId":"{{upstream}}"}"""));

    private static CallToolResult Result(string json) => new() { StructuredContent = JsonDocument.Parse(json).RootElement };
}
