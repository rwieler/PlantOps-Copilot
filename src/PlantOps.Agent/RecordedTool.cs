using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace PlantOps.Agent;

/// <summary>An MCP tool whose results go through the <see cref="EvidenceLog"/> before the model sees them.</summary>
internal sealed class RecordedTool(McpClientTool tool, EvidenceLog log, Action<string>? onCall)
    : DelegatingAIFunction(tool)
{
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        if (!log.TryStartCall())
        {
            return new JsonObject { ["error"] = "Tool call limit reached. Conclude with what you have." };
        }

        var text = JsonSerializer.Serialize(arguments.ToDictionary());
        onCall?.Invoke($"{tool.Name} {text}");
        var result = await tool.CallAsync(arguments, cancellationToken: cancellationToken);
        return log.Record(tool.Name, text, result);
    }
}
