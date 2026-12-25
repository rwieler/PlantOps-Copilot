using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PlantOps.IntegrationTests;

/// <summary>Talks to the process without the SDK client, which could hide stray output.</summary>
public class StdioTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stdout_carries_only_protocol_messages_and_logs_go_to_stderr()
    {
        var directory = Directory.CreateTempSubdirectory("plantops-").FullName;
        try
        {
            using var process = Start("--scenario", "filler-low-fill", "--database", Path.Combine(directory, "test.db"));
            var stderr = process.StandardError.ReadToEndAsync(Token);

            await process.StandardInput.WriteLineAsync(
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
            var first = await process.StandardOutput.ReadLineAsync(Token);
            await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            await process.StandardInput.WriteLineAsync(
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_equipment_status","arguments":{"equipmentId":"nope"}}}""");
            var second = await process.StandardOutput.ReadLineAsync(Token);
            process.StandardInput.Close();
            var rest = await process.StandardOutput.ReadToEndAsync(Token);
            await process.WaitForExitAsync(Token);

            Assert.Equal(1, IdOf(first));
            Assert.Equal(2, IdOf(second));
            Assert.All(rest.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), line => IdOf(line));
            Assert.NotEmpty(await stderr);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData]
    [InlineData("--scenario", "nope")]
    public async Task Missing_or_unknown_scenario_stops_the_server_with_an_explanation(params string[] arguments)
    {
        using var process = Start(arguments);
        var stdout = process.StandardOutput.ReadToEndAsync(Token);
        var stderr = process.StandardError.ReadToEndAsync(Token);
        await process.WaitForExitAsync(Token);

        Assert.Equal(1, process.ExitCode);
        Assert.Empty(await stdout);
        Assert.Contains("filler-low-fill", await stderr, StringComparison.Ordinal);
    }

    private static int? IdOf(string? line)
    {
        Assert.NotNull(line);
        using var message = JsonDocument.Parse(line);
        Assert.Equal("2.0", message.RootElement.GetProperty("jsonrpc").GetString());
        return message.RootElement.TryGetProperty("id", out var id) ? id.GetInt32() : null;
    }

    private static Process Start(params string[] arguments) =>
        Process.Start(new ProcessStartInfo("dotnet", [ServerFixture.ServerPath, .. arguments])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        })!;
}
