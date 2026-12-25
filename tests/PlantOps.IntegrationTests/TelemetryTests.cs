using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using ModelContextProtocol.Client;
using PlantOps.Agent;
using static PlantOps.IntegrationTests.ScriptedChatClient;

namespace PlantOps.IntegrationTests;

public class TelemetryTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Investigation_is_one_trace_without_the_question_or_the_answer()
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is AgentTelemetry.SourceName or "Experimental.ModelContextProtocol",
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var model = new ScriptedChatClient(
            Call(("get_equipment_status", new() { ["equipmentId"] = "FILLER-03" }), ("search_manuals", new() { ["query"] = "filter" })),
            Say("SECRETNOTES"),
            Say("""{"evidence":[{"ref":"E1","fact":"f"}],"sources":[],"diagnosis":"SECRETANSWER","answered":true,"confidence":"Low","uncertainty":"u","nextStep":"n"}"""));

        await new Investigator(new("scripted", model, _ => { }), await server.Client.ListToolsAsync(cancellationToken: Token), new())
            .InvestigateAsync("SECRETQUESTION", cancellationToken: Token);

        // Other tests run at the same time, so keep only the trace that contains this investigation.
        var root = activities.Single(a => a.OperationName == "investigate" && a.GetTagItem("plantops.tool_calls") is 2 && a.GetTagItem("plantops.confidence") is "Low");
        var trace = activities.Where(a => a.TraceId == root.TraceId).ToList();
        Assert.Equal(true, root.GetTagItem("plantops.answered"));
        Assert.Equal(3, trace.Count(a => a.OperationName.StartsWith("chat", StringComparison.Ordinal)));
        // The MCP client adds its details to the span of the tool instead of creating another one.
        Assert.Equal(2, trace.Count(a => a.OperationName.StartsWith("execute_tool", StringComparison.Ordinal) && a.GetTagItem("mcp.method.name") is "tools/call"));
        var recorded = string.Join('\n', trace.SelectMany(a => a.TagObjects.Concat(a.Events.SelectMany(e => e.Tags))).Select(t => $"{t.Key}={t.Value}"));
        Assert.DoesNotContain("SECRET", recorded, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Server_joins_the_trace_of_its_client()
    {
        var directory = Directory.CreateTempSubdirectory("plantops-").FullName;
        using var collector = new FakeCollector();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "test" or "Experimental.ModelContextProtocol",
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        using var source = new ActivitySource("test");
        try
        {
            ActivityTraceId traceId;
            await using (var client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
            {
                Command = "dotnet",
                Arguments = [ServerFixture.ServerPath, "--scenario", "filler-low-fill", "--database", Path.Combine(directory, "test.db")],
                EnvironmentVariables = new Dictionary<string, string?>
                {
                    ["OTEL_EXPORTER_OTLP_ENDPOINT"] = collector.Address,
                    ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
                    ["OTEL_BSP_SCHEDULE_DELAY"] = "100",
                },
            }), cancellationToken: Token))
            {
                using var activity = source.StartActivity("call")!;
                traceId = activity.TraceId;
                await client.CallToolAsync("list_active_alarms", cancellationToken: Token);
                activity.Stop();
                await collector.WaitForAsync(Convert.FromHexString(traceId.ToHexString()), Token);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Command_line_and_its_server_export_to_the_same_collector()
    {
        var directory = Directory.CreateTempSubdirectory("plantops-").FullName;
        using var collector = new FakeCollector();
        using var ollama = new FakeOllama();
        try
        {
            var start = new ProcessStartInfo("dotnet",
            [
                Path.Combine(AppContext.BaseDirectory, "plantops.dll"), "ask", "SECRETQUESTION", "--scenario", "filler-low-fill",
                "--provider", "ollama", "--model", "fake", "--ollama", ollama.Address, "--database", Path.Combine(directory, "test.db"),
            ])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.Environment["OTEL_EXPORTER_OTLP_ENDPOINT"] = collector.Address;
            start.Environment["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf";
            start.Environment["OTEL_BSP_SCHEDULE_DELAY"] = "50";

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(Token);
            var error = process.StandardError.ReadToEndAsync(Token);
            await process.WaitForExitAsync(Token);

            Assert.True(process.ExitCode == 0, await error);
            Assert.Contains("SECRETANSWER", await output, StringComparison.Ordinal);
            await collector.WaitForAsync("plantops-agent"u8.ToArray(), Token);
            await collector.WaitForAsync("plantops-mcp-server"u8.ToArray(), Token);
            await collector.WaitForAsync("gen_ai.client.token.usage"u8.ToArray(), Token);
            Assert.False(collector.Received("SECRET"u8.ToArray()));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Receives OTLP over HTTP and searches the raw bytes.</summary>
    private sealed class FakeCollector : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly ConcurrentQueue<byte[]> _bodies = new();

        public FakeCollector()
        {
            Address = $"http://localhost:{FakeOllama.FreePort()}";
            _listener.Prefixes.Add(Address + "/");
            _listener.Start();
            _ = ServeAsync();
        }

        public string Address { get; }

        public void Dispose() => _listener.Close();

        public bool Received(byte[] content) => _bodies.Any(b => b.AsSpan().IndexOf(content) >= 0);

        public async Task WaitForAsync(byte[] content, CancellationToken cancellationToken)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(TimeSpan.FromSeconds(15));
            while (!Received(content))
            {
                await Task.Delay(50, limit.Token);
            }
        }

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    var context = await _listener.GetContextAsync();
                    using var body = new MemoryStream();
                    await context.Request.InputStream.CopyToAsync(body);
                    _bodies.Enqueue(body.ToArray());
                    context.Response.Close();
                }
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                // The listener was closed.
            }
        }
    }
}
