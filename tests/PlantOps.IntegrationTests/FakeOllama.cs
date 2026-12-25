using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using PlantOps.Tests.Shared;

namespace PlantOps.IntegrationTests;

/// <summary>
/// Answers Ollama's embedding endpoint over HTTP, so the server under test runs unchanged,
/// with its real client and without a model.
/// </summary>
internal sealed class FakeOllama : IDisposable
{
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

    private static int FreePort()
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
            else
            {
                context.Response.StatusCode = 404;
            }

            context.Response.Close();
        }
    }
}
