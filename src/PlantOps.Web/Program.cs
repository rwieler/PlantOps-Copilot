using PlantOps.Agent;
using PlantOps.Domain;
using PlantOps.Rag;
using PlantOps.Storage;
using PlantOps.Web;
using PlantOps.Web.Components;

// The program's own directory has the manuals and the server, wherever it is started from.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
    ApplicationName = typeof(WebSettings).Assembly.GetName().Name,
});
WebSettings settings;
ChatModel chat;
try
{
    settings = WebSettings.Load(builder.Configuration);
    chat = settings.CreateChatModel();
}
catch (InvalidDataException ex)
{
    await Console.Error.WriteLineAsync(ex.Message);
    return 1;
}

using var telemetry = AgentTelemetry.Start();
using var client = chat.Client;
builder.AddLocalOnly(settings.Port);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(chat);
builder.Services.AddSingleton(PlantDatabase.Open(settings.Database));
builder.Services.AddSingleton<IProposalReviewer, SqliteProposalReviewer>();
builder.Services.AddSingleton<IInvestigationRunner, InvestigationRunner>();
builder.Services.AddSingleton(new ManualLibrary(
    ManualChunker.LoadDirectory(Path.Combine(AppContext.BaseDirectory, "manuals"))));

var app = builder.Build();
app.UseLocalOnly();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine($"Open http://localhost:{settings.Port} in a browser. Press Ctrl+C to stop."));
await app.RunAsync();
return 0;
