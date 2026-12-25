using PlantOps.Agent;

namespace PlantOps.Web;

public interface IInvestigationRunner
{
    string ModelName { get; }

    /// <exception cref="InvestigationException">The model or the server failed, or time ran out.</exception>
    Task<Answer> RunAsync(string scenario, string question, Action<string> onStep, CancellationToken cancellationToken);
}

/// <summary>Runs one investigation at a time: two would compete for the same local model and both would be slow.</summary>
public sealed class InvestigationRunner(WebSettings settings, ChatModel chat) : IInvestigationRunner, IDisposable
{
    private readonly SemaphoreSlim _turn = new(1);

    public string ModelName => chat.Name;

    public async Task<Answer> RunAsync(
        string scenario, string question, Action<string> onStep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onStep);

        if (!_turn.Wait(0, CancellationToken.None))
        {
            onStep("waiting for another investigation to finish");
            await _turn.WaitAsync(cancellationToken);
        }

        try
        {
            onStep("starting the plant server");
            await using var server = await PlantServer.StartAsync(
                scenario, settings.Database, settings.Ollama, null, cancellationToken);
            var tools = await server.ListToolsAsync(cancellationToken: cancellationToken);
            onStep("thinking");
            return await new Investigator(chat, tools, new InvestigatorOptions())
                .InvestigateAsync(question, onStep, cancellationToken);
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose() => _turn.Dispose();
}
