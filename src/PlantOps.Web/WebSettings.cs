using PlantOps.Agent;
using PlantOps.Storage;

namespace PlantOps.Web;

/// <summary>Uses the same PLANTOPS_* variables as the command line. An option such as <c>--model</c> wins.</summary>
public sealed record WebSettings(
    int Port, string Database, string Provider, string Model, Uri Ollama, string? AzureEndpoint)
{
    public static WebSettings Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var port = Get("port") ?? "5210";
        var ollama = Get("ollama") ?? "http://localhost:11434";
        var provider = Get("provider") ?? "ollama";
        return new(
            int.TryParse(port, out var number) && number is > 0 and <= 65535
                ? number
                : throw new InvalidDataException("--port must be between 1 and 65535."),
            Get("database") ?? PlantDatabase.DefaultPath,
            provider is "ollama" or "azure" ? provider : throw new InvalidDataException("--provider must be ollama or azure."),
            Get("model") ?? "qwen3:8b",
            Uri.TryCreate(ollama, UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
                ? address!
                : throw new InvalidDataException("--ollama needs an address that starts with http or https."),
            Get("azure-endpoint"));

        string? Get(string name) =>
            configuration[name] is { Length: > 0 } option ? option
            : configuration["PLANTOPS_" + name.Replace('-', '_').ToUpperInvariant()] is { Length: > 0 } variable ? variable
            : null;
    }

    public ChatModel CreateChatModel() => Provider == "azure"
        ? ChatModel.AzureOpenAI(
            Uri.TryCreate(AzureEndpoint, UriKind.Absolute, out var endpoint) && endpoint.Scheme == Uri.UriSchemeHttps
                ? endpoint
                : throw new InvalidDataException("--azure-endpoint needs an address that starts with https."),
            Model)
        : ChatModel.Ollama(Ollama, Model);
}
