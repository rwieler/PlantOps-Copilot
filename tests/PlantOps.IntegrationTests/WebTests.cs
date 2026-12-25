using System.Diagnostics;
using System.Net;
using PlantOps.Agent;
using PlantOps.Domain;
using PlantOps.Web;

namespace PlantOps.IntegrationTests;

/// <summary>Runs the real web program.</summary>
public sealed class WebTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("plantops-").FullName;
    private readonly HttpClient _http = new() { BaseAddress = new($"http://localhost:{FakeOllama.FreePort()}") };
    private Process? _process;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string DatabasePath => Path.Combine(_directory, "test.db");

    public async ValueTask InitializeAsync()
    {
        // Another working directory, so that nothing depends on the place it is started from.
        _process = Process.Start(new ProcessStartInfo(
            "dotnet", [Path.Combine(AppContext.BaseDirectory, "PlantOps.Web.dll"), "--port", $"{_http.BaseAddress!.Port}", "--database", DatabasePath])
        {
            WorkingDirectory = _directory,
            RedirectStandardOutput = true,
        })!;
        while (await _process.StandardOutput.ReadLineAsync(Token) is { } line)
        {
            if (line.StartsWith("Open http", StringComparison.Ordinal))
            {
                _ = _process.StandardOutput.ReadToEndAsync(CancellationToken.None);
                return;
            }
        }

        Assert.Fail("The web program ended before it was ready.");
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        if (_process is not null)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync(CancellationToken.None);
            _process.Dispose();
        }

        // Windows can keep the files of a killed process locked for a moment.
        for (var attempt = 1; Directory.Exists(_directory); attempt++)
        {
            try
            {
                Directory.Delete(_directory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 20)
            {
                await Task.Delay(100, CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task Pages_scripts_and_manuals_are_served()
    {
        Assert.Contains("FILLER-03", await _http.GetStringAsync("/", Token), StringComparison.Ordinal);
        Assert.NotEmpty(await _http.GetStringAsync("/_framework/blazor.web.js", Token));
        Assert.NotEmpty(await _http.GetStringAsync("/app.css", Token));
        Assert.Contains("id=\"s-", await _http.GetStringAsync("/manuals/filler.md", Token), StringComparison.Ordinal);
        foreach (var missing in new[] { "/manuals/nope.md", "/manuals/..%2FPlantOps.Web.deps.json", "/plantops.deps.json" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(missing, Token)).StatusCode);
        }
    }

    [Theory]
    [InlineData("Host", "evil.example", HttpStatusCode.BadRequest)]
    [InlineData("Origin", "https://evil.example", HttpStatusCode.Forbidden)]
    [InlineData("Origin", "null", HttpStatusCode.Forbidden)]
    [InlineData("Origin", null, HttpStatusCode.OK)]
    public async Task Other_websites_cannot_use_the_program(string header, string? value, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.TryAddWithoutValidation(header, value ?? _http.BaseAddress!.GetLeftPart(UriPartial.Authority));

        Assert.Equal(expected, (await _http.SendAsync(request, Token)).StatusCode);
    }

    [Fact]
    public async Task Investigation_runs_through_the_real_server_process()
    {
        using var ollama = new FakeOllama();
        var chat = ChatModel.Ollama(new(ollama.Address), "fake");
        using var client = chat.Client;
        using var runner = new InvestigationRunner(
            new(1, DatabasePath, "ollama", "fake", new(ollama.Address), null), chat);
        var steps = new List<string>();

        var answer = await runner.RunAsync("filler-low-fill", "Status?", steps.Add, Token);

        Assert.True(answer.Answered);
        Assert.Contains(steps, s => s.StartsWith("get_equipment_status", StringComparison.Ordinal));
    }
}
