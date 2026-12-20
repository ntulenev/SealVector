namespace SealVector.Tests.Embeddings;

internal sealed class EmbeddingHandler : HttpMessageHandler
{
    internal EmbeddingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    {
        ArgumentNullException.ThrowIfNull(send);
        _send = send;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
        _send(request, token);

    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;
}
