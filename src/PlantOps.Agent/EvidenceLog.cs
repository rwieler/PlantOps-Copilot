using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace PlantOps.Agent;

/// <summary>A fact returned by a tool during one investigation.</summary>
/// <param name="Ref">Short name given by this program, such as <c>E1</c> for plant data or <c>M1</c> for a manual.</param>
/// <param name="Origin">The tool and arguments, or the manual and section.</param>
/// <param name="Document">Set only for manuals, together with <paramref name="Section"/>.</param>
public sealed record EvidenceItem(string Ref, string Origin, JsonNode Content, string? Document = null, string? Section = null);

/// <summary>
/// Collects what the tools really returned. The model cites evidence by reference, so a citation
/// can be checked and a source can never be made up.
/// </summary>
public sealed class EvidenceLog
{
    /// <summary>Protects against a model that asks for many calls in each turn.</summary>
    public const int MaxCalls = 20;

    private readonly Lock _lock = new();
    private readonly List<EvidenceItem> _items = [];
    private readonly List<long> _proposalIds = [];
    private readonly List<string> _failures = [];
    private readonly List<(string Tool, string Arguments)> _recorded = [];
    private int _calls;

    public IReadOnlyList<EvidenceItem> Items
    {
        get { lock (_lock) { return [.. _items]; } }
    }

    public IReadOnlyList<long> ProposalIds
    {
        get { lock (_lock) { return [.. _proposalIds]; } }
    }

    /// <summary>Tools that returned an error, with the message.</summary>
    public IReadOnlyList<string> Failures
    {
        get { lock (_lock) { return [.. _failures]; } }
    }

    /// <summary>Every call, including those that failed or found nothing.</summary>
    public IReadOnlyList<(string Tool, string Arguments)> Calls
    {
        get { lock (_lock) { return [.. _recorded]; } }
    }

    public bool TryStartCall()
    {
        lock (_lock)
        {
            return ++_calls <= MaxCalls;
        }
    }

    /// <summary>Records a result and returns the JSON to show to the model.</summary>
    public JsonNode Record(string tool, string arguments, CallToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_lock)
        {
            _recorded.Add((tool, arguments));
            if (result.IsError is true || result.StructuredContent is not { } content)
            {
                var message = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? "Unexpected result.";
                _failures.Add($"{tool}: {message}");
                return new JsonObject { ["error"] = message };
            }

            var data = JsonNode.Parse(content.GetRawText())!;
            switch (tool)
            {
                case "propose_action":
                    _proposalIds.Add(data["proposalId"]!.GetValue<long>());
                    return data;
                case "search_manuals":
                    return new JsonObject
                    {
                        ["passages"] = new JsonArray([.. data["passages"]!.AsArray().Select(p => RecordPassage(p!))]),
                    };
                default:
                    var item = Add("E", $"{tool} {arguments}", data);
                    return new JsonObject { ["ref"] = item.Ref, ["data"] = data };
            }
        }
    }

    private JsonObject RecordPassage(JsonNode passage)
    {
        var document = passage["document"]!.GetValue<string>();
        var section = passage["section"]!.GetValue<string>();
        var text = passage["text"]!.GetValue<string>();

        // Two searches often return the same passage.
        var item = _items.Find(i => i.Document == document && i.Section == section && i.Content.GetValue<string>() == text)
            ?? Add("M", $"{document}, {section}", JsonValue.Create(text), document, section);
        return new JsonObject { ["ref"] = item.Ref, ["document"] = document, ["section"] = section, ["text"] = text };
    }

    private EvidenceItem Add(string prefix, string origin, JsonNode content, string? document = null, string? section = null)
    {
        var number = _items.Count(i => i.Ref.StartsWith(prefix, StringComparison.Ordinal)) + 1;
        var item = new EvidenceItem($"{prefix}{number}", origin, content.DeepClone(), document, section);
        _items.Add(item);
        return item;
    }
}
