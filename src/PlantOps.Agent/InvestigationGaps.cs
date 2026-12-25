using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PlantOps.Agent;

/// <summary>
/// Finds steps that the model skipped. Small models often conclude too early even when the
/// instructions forbid it, so the program checks and asks for the missing step.
/// </summary>
public static partial class InvestigationGaps
{
    /// <summary>Returns what to ask for next, or null when nothing is missing.</summary>
    public static string? Find(string question, EvidenceLog log)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(log);

        var searches = log.Calls.Where(c => c.Tool == "search_manuals").Select(c => c.Arguments).ToList();
        var statuses = Results(log, "get_equipment_status")
            .Select(s => (Id: Text(s, "equipmentId"), State: Text(s, "state"), Upstream: Text(s, "upstreamEquipmentId")))
            .ToList();
        var faulted = statuses.Find(s => s.State == "Faulted").Id;
        if (faulted is null)
        {
            // The last machine checked in the chain is where the search stopped.
            var waiting = statuses.FindLast(s => s.State == "Starved" && s.Upstream is not null && !statuses.Any(o => o.Id == s.Upstream));
            if (waiting.Id is not null)
            {
                return $"{waiting.Id} is Starved, so it is waiting for bottles and is not the cause. Get the status of {waiting.Upstream}, which feeds it, and continue upstream until you find the Faulted machine. Then search the manuals for its alarm and symptoms.";
            }
        }
        else if (Results(log, "list_active_alarms")
            .SelectMany(a => a["alarms"]!.AsArray())
            .Where(a => Text(a!, "equipmentId") == faulted)
            .Select(a => Text(a!, "code")!)
            .FirstOrDefault(code => !searches.Exists(s => s.Contains(code, StringComparison.OrdinalIgnoreCase))
                && !log.Items.Any(i => i.Section?.Contains(code, StringComparison.Ordinal) is true)) is { } alarm)
        {
            return $"{faulted} is Faulted and has the alarm {alarm}, which you have not looked up. Search the manuals for {alarm} and compare what they say with the readings of {faulted}.";
        }

        if (searches.Count == 0)
        {
            return "You have not searched the manuals. If the question is about a cause, a procedure or anything else that a manual could explain, call search_manuals now with the alarm code and the symptoms, and compare the readings with the normal ranges. Otherwise finish your notes.";
        }

        return AsksForProposal().IsMatch(question) && !log.Calls.Any(c => c.Tool == "propose_action")
            ? "The user asked for a proposal and none was recorded. If the evidence supports an action, call propose_action once, with the evidence as justification. Otherwise explain why not."
            : null;
    }

    private static IEnumerable<JsonNode> Results(EvidenceLog log, string tool) =>
        log.Items.Where(i => i.Origin.StartsWith(tool, StringComparison.Ordinal)).Select(i => i.Content);

    private static string? Text(JsonNode content, string property) => content[property]?.GetValue<string>();

    [GeneratedRegex(@"\bpropos(e|al)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsksForProposal();
}
