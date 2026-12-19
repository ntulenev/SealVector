using System.Collections.Concurrent;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry.Exporter;

using Playground;

using SealVector.Client;

namespace SealVector.Tests;

[Collection(nameof(TelemetryCollection))]
[Trait("Category", "Integration")]
public sealed class TelemetryTests
{
    [Fact]
    public async Task OptInExportsBoundedSignalsWithoutSearchTextAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var baseline = application.CreateClient();
        var offline = new VectorClient(baseline);
        var request = new SearchRequest("Manchester United") { Hybrid = true };
        var original = await offline.SearchAsync("teams", request);
        var absent = await Assert.ThrowsAsync<HttpRequestException>(() =>
            offline.SearchAsync("missing-team", request));
        var packets = new ConcurrentQueue<string>();
        await using var factory = application.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("EnableTelemetry", "true");
            builder.ConfigureServices(services => services.PostConfigureAll<OtlpExporterOptions>(settings =>
            {
                settings.Protocol = OtlpExportProtocol.HttpProtobuf;
                settings.Endpoint = new Uri("http://127.0.0.1:4318");
                settings.HttpClientFactory = () => new HttpClient(new CollectorHandler(packets));
            }));
        });
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        var traced = await client.SearchAsync("teams", request);
        Assert.Equal(original.Hits.Select(hit => hit.Id), traced.Hits.Select(hit => hit.Id));
        var failed = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchAsync("missing-team", request));
        Assert.Equal(absent.StatusCode, failed.StatusCode);
        var search = factory.Services.GetRequiredService<ISearchService>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            search.SearchAsync(new("teams"), new("Man Utd", null, 1), new CancellationToken(true)));
        await factory.DisposeAsync();
        var data = string.Concat(packets);
        Assert.Contains("search.mode", data);
        Assert.Contains("hybrid", data);
        Assert.Contains("cache.hit", data);
        Assert.Contains("sealvector.search.completed", data);
        Assert.Contains("sealvector.search.failed", data);
        Assert.Contains("sealvector.search.canceled", data);
        Assert.Contains("sealvector.embedding.duration", data);
        Assert.Contains("sealvector.ranking.duration", data);
        Assert.Contains("sealvector.search.input_tokens", data);
        Assert.DoesNotContain("Manchester United", data);
        Assert.DoesNotContain("missing-team", data);
    }
}
