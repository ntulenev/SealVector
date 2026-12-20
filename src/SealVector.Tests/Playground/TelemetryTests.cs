using System.Collections.Concurrent;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;

using Playground;

using SealVector.Abstractions.Search;
using SealVector.Client;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Playground;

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
        var flushed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var factory = application.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("EnableTelemetry", "true");
            builder.ConfigureServices(services => services.PostConfigureAll<MetricReaderOptions>(options =>
            {
                const int INTERVAL_MS = 200;
                options.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = INTERVAL_MS;
            }));
            builder.ConfigureServices(services => services.PostConfigureAll<OtlpExporterOptions>(settings =>
            {
                settings.ExportProcessorType = ExportProcessorType.Simple;
                settings.Protocol = OtlpExportProtocol.HttpProtobuf;
                settings.Endpoint = new Uri("http://127.0.0.1:4318");
                settings.HttpClientFactory = () => new HttpClient(new CollectorHandler(packets, flushed));
            }));
        });
        using var http = factory.CreateClient();
        const string TRACE_PARENT = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";
        http.DefaultRequestHeaders.Add("traceparent", TRACE_PARENT);
        var client = new VectorClient(http);
        var traced = await client.SearchAsync("teams", request);
        Assert.Equal(original.Hits.Select(hit => hit.Id), traced.Hits.Select(hit => hit.Id));
        var failed = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchAsync("missing-team", request));
        Assert.Equal(absent.StatusCode, failed.StatusCode);
        var search = factory.Services.GetRequiredService<ISearchService>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            search.SearchAsync(new("teams"), new("Man Utd", null, 1), new CancellationToken(true)));
        const int DEADLINE_SECONDS = 10;
        await flushed.Task.WaitAsync(TimeSpan.FromSeconds(DEADLINE_SECONDS));
        Assert.Contains(packets, packet => packet.Contains("cache.hit", StringComparison.Ordinal)
            && !packet.Contains("sealvector.search.completed", StringComparison.Ordinal));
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
