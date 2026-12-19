using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace SealVector.Tests;

internal sealed class CollectorHandler(ConcurrentQueue<string> packets) : HttpMessageHandler
{
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        request.Content!.CopyTo(buffer, null, cancellationToken);
        packets.Enqueue(Encoding.UTF8.GetString(buffer.ToArray()));
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken) => Task.FromResult(Send(request, cancellationToken));
}
