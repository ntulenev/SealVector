using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Playground;

using SealVector.Abstractions.Embeddings;
using SealVector.Client;
using SealVector.Embeddings;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Tests.Embeddings;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Playground;

[Trait("Category", "Integration")]
public sealed class HostedEmbeddingTests
{
    [Fact]
    public async Task HostedImportAndSearchSendOnlyMissingLabelsAsync()
    {
        var requests = new List<string[]>();
        async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.openai.com/v1/embeddings", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(TEST_KEY, request.Headers.Authorization?.Parameter);
            var content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var body = await content.ReadFromJsonAsync<JsonElement>(token);
            Assert.Equal(["dimensions", "encoding_format", "input", "model"],
                body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(OpenAiOptions.SMALL, body.GetProperty("model").GetString());
            Assert.Equal(256, body.GetProperty("dimensions").GetInt32());
            Assert.Equal("float", body.GetProperty("encoding_format").GetString());
            var labels = body.GetProperty("input").Deserialize<string[]>()!;
            requests.Add(labels);
            var data = labels.Select((_, index) =>
            {
                var embedding = new float[256];
                embedding[index] = 1;
                return new { index, embedding };
            }).Reverse();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { data, usage = new { prompt_tokens = labels.Length } })
            };
        }

        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, RespondAsync);
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new(new(OpenAiOptions.SMALL, 256)));
        var supplied = new float[256];
        supplied[^1] = 1;
        Document[] clubs =
        [
            new("harbor", "Harbor Athletic", new Dictionary<string, string> { ["country"] = "England" }),
            new("mun", "Manchester United"),
            new("park", "Park Town", Vector: supplied),
            new("york", "York City")
        ];
        Assert.Equal(2, await client.UpsertAsync("clubs", clubs));
        Assert.Equal(["Harbor Athletic", "York City"], Assert.Single(requests));
        Assert.Equal(1, (await client.GetAsync("clubs", "york")).Vector![1]);
        var cached = await client.SearchAsync("clubs", new("Manchester United", TopK: 1));
        Assert.Equal("mun", Assert.Single(cached.Hits).Id);
        Assert.Equal(0, cached.Tokens);
        Assert.Single(requests);
        var live = await client.SearchAsync("clubs", new("Harbor AFC", TopK: 1));
        Assert.Equal("harbor", Assert.Single(live.Hits).Id);
        Assert.Equal(1, live.Tokens);
        Assert.Equal(["Harbor AFC"], requests.Last());
        var repeat = await client.SearchAsync("clubs", new("Harbor AFC", TopK: 1));
        Assert.Equal("harbor", Assert.Single(repeat.Hits).Id);
        Assert.Equal(EmbeddingSource.Replay, cached.Source);
        Assert.Equal(EmbeddingSource.OpenAI, live.Source);
        Assert.Equal(EmbeddingSource.Cache, repeat.Source);
        Assert.Equal(EmbeddingSource.Replay, (await client.SearchAsync("clubs", new("Bayern München"))).Source);
        Assert.Equal(EmbeddingSource.Supplied, (await client.SearchAsync("clubs", new(Vector: supplied))).Source);
        Assert.False(cached.CacheHit);
        Assert.False(live.CacheHit);
        Assert.True(repeat.CacheHit);
        Assert.Equal(0, repeat.Tokens);
        Assert.Equal(2, requests.Count);
    }

    [Fact]
    public async Task ConcurrentSearchesShareOneSuccessfulRetryAsync()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
            entered.TrySetResult();
            await release.Task.WaitAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"data":[{"index":0,"embedding":[1,0]}],"usage":{"prompt_tokens":2}}
                    """)
            };
        }
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, RespondAsync);
        var provider = factory.Services.GetRequiredService<IEmbeddingProvider>();
        var space = new VectorSpace(OpenAiOptions.SMALL, 2);
        const string NAME = "Harbor AFC";
        const int TIMEOUT_SECONDS = 15;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TIMEOUT_SECONDS));
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.GenerateAsync(space, NAME, timeout.Token));
        var first = provider.GenerateAsync(space, NAME, timeout.Token);
        await entered.Task.WaitAsync(timeout.Token);
        var second = provider.GenerateAsync(space, NAME, timeout.Token);
        using var canceled = new CancellationTokenSource();
        var third = provider.GenerateAsync(space, NAME, canceled.Token);
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => third);
        release.SetResult();
        Assert.Equal(2, (await first).InputTokens);
        Assert.Equal(0, (await second).InputTokens);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ProviderTimeoutUsesTheSameRedactedGatewayResponseAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, (_, _) =>
            throw new TaskCanceledException("private timeout detail", new TimeoutException()));
        using var http = factory.CreateClient();
        using var response = await http.PostAsJsonAsync("/api/collections/teams/search", new SearchRequest("York AFC"));
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Embedding request failed.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("private timeout detail", problem.GetRawText());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "private provider detail")]
    [InlineData(HttpStatusCode.OK, "broken JSON")]
    [InlineData(HttpStatusCode.OK, """{"data":[null],"usage":{"prompt_tokens":2}}""")]
    [InlineData(HttpStatusCode.OK, """{"data":[{"index":0,"embedding":[0,0]}],"usage":{"prompt_tokens":2}}""")]
    public async Task ProviderErrorsAreRedactedAndLeaveTheBatchUnchangedAsync(HttpStatusCode code, string body)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, (_, _) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) }));
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new(new(OpenAiOptions.SMALL, 2)));
        await client.UpsertAsync("clubs", [new("mun", "Manchester United", Vector: [1, 0])]);
        Document[] batch = [new("mun", "Changed", Vector: [0, 1]), new("lee", "Leeds United")];
        using var response = await http.PostAsJsonAsync("/api/collections/clubs/records", batch);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Embedding request failed.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain(body, problem.GetRawText());
        Assert.DoesNotContain(TEST_KEY, problem.GetRawText());
        Assert.Equal("Manchester United", (await client.GetAsync("clubs", "mun")).Text);
        Assert.Equal(1, (await client.ListAsync()).Single(c => c.Name == "clubs").Count);
    }

    private static WebApplicationFactory<PlaygroundHost> Hosted(WebApplicationFactory<PlaygroundHost> application,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        application.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("EnableOpenAI", "true");
            builder.UseSetting(OpenAiOptions.KEY, TEST_KEY);
            builder.ConfigureServices(services => services.ConfigureHttpClientDefaults(client =>
                client.ConfigurePrimaryHttpMessageHandler(() => new EmbeddingHandler(send))));
        });

    private const string TEST_KEY = "test-key";
}
