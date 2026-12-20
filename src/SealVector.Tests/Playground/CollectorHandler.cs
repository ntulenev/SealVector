using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace SealVector.Tests.Playground;

internal sealed class CollectorHandler(ConcurrentQueue<string> packets, TaskCompletionSource flushed)
    : HttpMessageHandler
{
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        request.Content!.CopyTo(buffer, null, cancellationToken);
        var payload = Encoding.UTF8.GetString(buffer.ToArray());
        packets.Enqueue(payload);
        if (payload.Contains("sealvector.search.canceled", StringComparison.Ordinal))
        {
            flushed.TrySetResult();
        }
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken) => Task.FromResult(Send(request, cancellationToken));
}
