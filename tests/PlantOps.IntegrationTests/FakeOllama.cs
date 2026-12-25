using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using PlantOps.Tests.Shared;

namespace PlantOps.IntegrationTests;

/// <summary>
/// Answers Ollama's embedding and chat endpoints over HTTP, so the programs under test run
/// unchanged, with their real client and without a model.
/// </summary>
internal sealed class FakeOllama : IDisposable
{
    private const string Report = """{"evidence":[{"ref":"E1","fact":"f"}],"sources":[],"diagnosis":"SECRETANSWER","answered":true,"confidence":"Low","uncertainty":"u","nextStep":"n"}""";

    private readonly HttpListener _listener = new();

    public FakeOllama()
    {
        Address = $"http://localhost:{FreePort()}";
        _listener.Prefixes.Add(Address + "/");
        _listener.Start();
        _ = ServeAsync();
    }

    public string Address { get; }

    public void Dispose() => _listener.Close();

    internal static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return; // The listener was closed.
            }

            if (context.Request.Url?.AbsolutePath == "/api/embed")
            {
                using var request = await JsonDocument.ParseAsync(context.Request.InputStream);
                var inputs = request.RootElement.GetProperty("input").EnumerateArray().Select(i => i.GetString()!);
                context.Response.ContentType = "application/json";
                await JsonSerializer.SerializeAsync(
                    context.Response.OutputStream,
                    new { model = "nomic-embed-text", embeddings = inputs.Select(BagOfWords.Embed) });
            }
            else if (context.Request.Url?.AbsolutePath == "/api/chat")
            {
                // One tool call, then notes, then the report when a JSON format is requested.
                using var request = await JsonDocument.ParseAsync(context.Request.InputStream);
                var isReport = request.RootElement.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Object;
                var hasResult = request.RootElement.GetProperty("messages").EnumerateArray().Any(m => m.GetProperty("role").GetString() == "tool");
                object message = isReport ? new { role = "assistant", content = Report }
                    : hasResult ? new { role = "assistant", content = "Notes" }
                    : new { role = "assistant", content = "", tool_calls = new[] { new { function = new { name = "get_equipment_status", arguments = new { equipmentId = "FILLER-03" } } } } };
                context.Response.ContentType = "application/x-ndjson";
                await JsonSerializer.SerializeAsync(
                    context.Response.OutputStream,
                    new { model = "fake", created_at = DateTime.UnixEpoch, message, done = true, done_reason = "stop", prompt_eval_count = 11, eval_count = 7 });
            }
            else
            {
                context.Response.StatusCode = 404;
            }

            context.Response.Close();
        }
    }
}
