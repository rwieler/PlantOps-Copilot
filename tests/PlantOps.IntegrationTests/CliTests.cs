using System.Diagnostics;
using Microsoft.Data.Sqlite;
using PlantOps.Domain;
using PlantOps.Storage;

namespace PlantOps.IntegrationTests;

/// <summary>Runs the real command line.</summary>
public sealed class CliTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("plantops-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string DatabasePath => Path.Combine(_directory, "test.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Approval_piped_from_another_program_is_refused()
    {
        var database = PlantDatabase.Open(DatabasePath);
        var proposal = await new SqliteProposalRecorder(database, TimeProvider.System).RecordAsync(
            new(EquipmentId.Parse("FILLER-03"), "Inspect the filter", "Pressure is high"), Token);

        var (exitCode, output, _) = await RunAsync($"approve {proposal.Id}\n", "proposals", "approve", $"{proposal.Id}");

        Assert.Equal(1, exitCode);
        Assert.Contains("interactive terminal", output, StringComparison.Ordinal);
        var stored = await new SqliteProposalReviewer(database, TimeProvider.System).GetAsync(proposal.Id, Token);
        Assert.Equal(ProposalStatus.Pending, stored!.Status);

        Assert.Contains("Inspect the filter", (await RunAsync("", "proposals", "list")).Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--scenario", "nope", "filler-low-fill")]
    [InlineData("--ollama", "http://localhost:1", "failed")]
    [InlineData("--ollama", "localhost", "--ollama")]
    [InlineData("--provider", "azure", "--azure-endpoint")]
    public async Task Problems_are_explained_without_a_stack_trace(string option, string value, string expected)
    {
        var (exitCode, output, error) = await RunAsync("", "ask", "Why did FILLER-03 stop?", option, value);

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains(expected, error, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", error, StringComparison.Ordinal);
    }

    private async Task<(int ExitCode, string Output, string Error)> RunAsync(string input, params string[] arguments)
    {
        var start = new ProcessStartInfo(
            "dotnet", [Path.Combine(AppContext.BaseDirectory, "plantops.dll"), .. arguments, "--database", DatabasePath])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var name in start.Environment.Keys.Where(k => k.StartsWith("PLANTOPS_", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(name);
        }

        using var process = Process.Start(start)!;
        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(Token);
        var error = process.StandardError.ReadToEndAsync(Token);
        await process.WaitForExitAsync(Token);
        return (process.ExitCode, await output, await error);
    }
}
