using Microsoft.Extensions.AI;

namespace SealVector.Tests;

internal sealed class ReviewChatClient : IChatClient
{
    internal ReviewChatClient(Func<IReadOnlyList<ChatMessage>, string> reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        _reply = reply;
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var answer = _reply(messages.ToArray());
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, answer))
        {
            Usage = new UsageDetails { InputTokenCount = 23, OutputTokenCount = 2 }
        };
        return Task.FromResult(response);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private readonly Func<IReadOnlyList<ChatMessage>, string> _reply;
}
