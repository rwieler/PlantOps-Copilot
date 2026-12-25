using System.Text.Json;
using PlantOps.Agent;

namespace PlantOps.Web;

/// <summary>Turns a progress message of the investigator into a sentence for an operator.</summary>
public static class StepText
{
    public static string Describe(string step)
    {
        ArgumentNullException.ThrowIfNull(step);

        var space = step.IndexOf(' ', StringComparison.Ordinal);
        var (tool, arguments) = space < 0 ? (step, "") : (step[..space], step[(space + 1)..]);
        var text = tool switch
        {
            "get_equipment_status" => $"Checking the status of {Argument("equipmentId", "a machine")}",
            "list_active_alarms" => "Listing the active alarms",
            "get_event_history" => $"Reading the event history of {Argument("equipmentId", "a machine")}",
            "search_manuals" => $"Searching the manuals for \"{Argument("query", "")}\"",
            "propose_action" => $"Recording a proposal for {Argument("equipmentId", "a machine")}",
            _ when step.Length > 0 => char.ToUpperInvariant(step[0]) + step[1..],
            _ => step,
        };
        return Terminal.Safe(text);

        // The arguments come from the model, so they can be missing or have another type.
        string Argument(string name, string fallback)
        {
            try
            {
                using var json = JsonDocument.Parse(arguments);
                return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(name, out var value)
                    ? value.ToString()
                    : fallback;
            }
            catch (JsonException)
            {
                return fallback;
            }
        }
    }
}
