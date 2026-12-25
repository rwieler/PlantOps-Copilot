using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using PlantOps.Domain;
using PlantOps.McpServer;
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

// stdout carries the protocol, so every log goes to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IEquipmentDataSource>(new SimulatedEquipmentDataSource(scenario));
builder.Services.AddSingleton(PlantDatabase.Open(builder.Configuration["database"] ?? PlantDatabase.DefaultPath));
builder.Services.AddSingleton<IProposalRecorder, SqliteProposalRecorder>();
builder.Services.AddSingleton<IToolCallAudit, SqliteToolCallAudit>();
builder.Services.AddSingleton<ToolCallAuditor>();

builder.Services
    .AddMcpServer(options => options.ServerInfo = new Implementation { Name = "plantops", Version = "0.1.0" })
    .WithStdioServerTransport()
    .WithTools<PlantTools>(PlantTools.SerializerOptions)
    .WithRequestFilters(filters => filters.AddCallToolFilter(next => (context, cancellationToken) =>
        context.Services!.GetRequiredService<ToolCallAuditor>().RunAsync(
            context.Params, token => next(context, token), cancellationToken)));

await builder.Build().RunAsync();
return 0;
