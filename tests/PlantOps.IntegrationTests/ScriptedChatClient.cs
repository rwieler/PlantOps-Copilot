using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PlantOps.IntegrationTests;

/// <summary>A model that follows a script. The last step repeats if the agent keeps asking.</summary>
internal sealed class ScriptedChatClient(
    params Func<IReadOnlyList<ChatMessage>, CancellationToken, Task<ChatMessage>>[] steps) : IChatClient
{
    public List<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> Requests { get; } = [];

    public static Func<IReadOnlyList<ChatMessage>, CancellationToken, Task<ChatMessage>> Say(string text) =>
        (_, _) => Task.FromResult(new ChatMessage(ChatRole.Assistant, text));

    public static Func<IReadOnlyList<ChatMessage>, CancellationToken, Task<ChatMessage>> Call(
        params (string Tool, Dictionary<string, object?> Arguments)[] calls) =>
        (_, _) => Task.FromResult(new ChatMessage(
            ChatRole.Assistant,
            [.. calls.Select(c => new FunctionCallContent(Guid.NewGuid().ToString("N"), c.Tool, c.Arguments))]));

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
    {
        var list = messages.ToList();
        var step = steps[Math.Min(Requests.Count, steps.Length - 1)];
        Requests.Add((list, options));
        return new(await step(list, cancellationToken));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
