using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using OllamaSharp;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using PlantOps.Domain;
using PlantOps.McpServer;
using PlantOps.Rag;
using PlantOps.Simulator;
using PlantOps.Storage;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,

    // MCP hosts choose the working directory. Do not read an appsettings.json that happens to be there.
    ContentRootPath = AppContext.BaseDirectory,
});

if (!ScenarioCatalog.TryGet(builder.Configuration["scenario"], out var scenario))
{
    await Console.Error.WriteLineAsync(
        $"Pass --scenario with one of: {string.Join(", ", ScenarioCatalog.All.Select(s => s.Id))}");
    return 1;
}

if (!Uri.TryCreate(builder.Configuration["ollama"] ?? "http://localhost:11434", UriKind.Absolute, out var ollamaUri)
    || (ollamaUri.Scheme != Uri.UriSchemeHttp && ollamaUri.Scheme != Uri.UriSchemeHttps))
{
    await Console.Error.WriteLineAsync("--ollama must be an http or https address.");
    return 1;
}

var manualsPath = builder.Configuration["manuals"] ?? Path.Combine(AppContext.BaseDirectory, "manuals");
if (!Directory.Exists(manualsPath))
{
    await Console.Error.WriteLineAsync($"Manuals directory not found: {manualsPath}");
    return 1;
}

// stdout carries the protocol, so every log goes to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IEquipmentDataSource>(new SimulatedEquipmentDataSource(scenario));
builder.Services.AddSingleton(PlantDatabase.Open(builder.Configuration["database"] ?? PlantDatabase.DefaultPath));
builder.Services.AddSingleton<IProposalRecorder, SqliteProposalRecorder>();
builder.Services.AddSingleton<IToolCallAudit, SqliteToolCallAudit>();
builder.Services.AddSingleton<IManualIndexStore, SqliteManualIndexStore>();
builder.Services.AddSingleton<IVectorIndex, InMemoryCosineIndex>();
builder.Services.AddSingleton(EmbeddingProfile.NomicEmbedText);
builder.Services.AddSingleton(ManualChunker.LoadDirectory(manualsPath));
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(services => new OllamaApiClient(
    new HttpClient { BaseAddress = ollamaUri, Timeout = TimeSpan.FromSeconds(60) },
    services.GetRequiredService<EmbeddingProfile>().Model));
builder.Services.AddSingleton<IManualSearch, ManualSearch>();
builder.Services.AddSingleton<ToolCallAuditor>();

builder.Services
    .AddMcpServer(options => options.ServerInfo = new Implementation { Name = "plantops", Version = "0.1.0" })
    .WithStdioServerTransport()
    .WithTools<PlantTools>(PlantTools.SerializerOptions)
    .WithRequestFilters(filters => filters.AddCallToolFilter(next => (context, cancellationToken) =>
        context.Services!.GetRequiredService<ToolCallAuditor>().RunAsync(
            context.Params, token => next(context, token), cancellationToken)));

// The standard variable turns telemetry on. There is no console exporter, because stdout belongs to the protocol.
if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService("plantops-mcp-server"))
        .WithTracing(traces => traces.AddSource("Experimental.ModelContextProtocol").AddOtlpExporter());
}

await builder.Build().RunAsync();
return 0;
