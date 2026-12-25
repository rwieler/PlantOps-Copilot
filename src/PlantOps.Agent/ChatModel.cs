using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using OpenAI;

namespace PlantOps.Agent;

/// <summary>A chat client together with the options its provider needs.</summary>
public sealed record ChatModel(string Name, IChatClient Client, Action<ChatOptions> Configure)
{
    /// <summary>
    /// Ollama silently drops the start of a conversation that does not fit, which would hide the
    /// instructions and the evidence. This size holds a full investigation.
    /// </summary>
    private const int ContextSize = 16384;

    public static ChatModel Ollama(Uri address, string model) => new(
        $"{model} (Ollama)",
        // The time limit belongs to the whole investigation, not to each request.
        new OllamaApiClient(new HttpClient { BaseAddress = address, Timeout = Timeout.InfiniteTimeSpan }, model),
        options =>
        {
            options.Temperature = 0;
            options.Seed = 1;
            options.AddOllamaOption(OllamaOption.NumCtx, ContextSize);

            // Reasoning multiplies the response time on a CPU.
            options.AddOllamaOption(OllamaOption.Think, false);
        });

    /// <summary>Uses the identity of <c>az login</c>, so there is no key to store.</summary>
    /// <param name="endpoint">The v1 address, such as <c>https://NAME.openai.azure.com/openai/v1/</c>.</param>
    public static ChatModel AzureOpenAI(Uri endpoint, string deployment) => new(
        $"{deployment} (Azure OpenAI)",
#pragma warning disable OPENAI001 // Signing in without a key is still marked as experimental in the OpenAI package.
        new OpenAIClient(
            new BearerTokenPolicy(new AzureCliCredential(), "https://ai.azure.com/.default"),
            new OpenAIClientOptions { Endpoint = endpoint })
#pragma warning restore OPENAI001
            .GetChatClient(deployment)
            .AsIChatClient(),
        _ => { });
}
