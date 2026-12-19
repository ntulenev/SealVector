using System.Net;
using System.Text;

namespace SealVector.Client.Tests;

internal sealed class ClubHandler(params string[] replies) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls.Add($"{request.Method} {request.RequestUri!.PathAndQuery}");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(replies[Calls.Count - 1], Encoding.UTF8, "application/json")
        });
    }

    internal List<string> Calls { get; } = [];
}
