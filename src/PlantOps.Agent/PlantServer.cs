using ModelContextProtocol.Client;

namespace PlantOps.Agent;

/// <summary>Starts the MCP server as a child process.</summary>
public static class PlantServer
{
    public static async Task<McpClient> StartAsync(
        string scenario, string databasePath, Uri ollama, Action<string>? onLog, CancellationToken cancellationToken)
    {
        string? lastLine = null;
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "plantops",
            Command = "dotnet",
            Arguments =
            [
                Path.Combine(AppContext.BaseDirectory, "PlantOps.McpServer.dll"),
                "--scenario", scenario,
                "--database", databasePath,
                "--ollama", ollama.ToString(),
            ],
            StandardErrorLines = line =>
            {
                lastLine = line;
                onLog?.Invoke(line);
            },
        });
        try
        {
            return await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvestigationException($"The plant server did not start. {lastLine}", ex);
        }
    }
}
