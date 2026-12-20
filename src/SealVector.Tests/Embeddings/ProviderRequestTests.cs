using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Embeddings.Hosting;
using SealVector.Embeddings.Protocol;
using SealVector.Models.Embeddings;

namespace SealVector.Tests.Embeddings;

[Trait("Category", "Unit")]
public sealed class ProviderRequestTests
{
    [Fact]
    public void MissingHostServicesAreIdentifiedBeforeTheFirstRequest()
    {
        using var services = Build((_, _) => throw new InvalidOperationException("Unexpected HTTP call."));
        var clients = services.GetRequiredService<IHttpClientFactory>();
        var settings = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenAiOptions>>();
        var decoder = services.GetRequiredService<IEmbeddingDecoder>();
        Assert.Throws<ArgumentNullException>("clients", () => ProviderFactory.CreateHosted(null!, settings, decoder));
        Assert.Throws<ArgumentNullException>("settings", () => ProviderFactory.CreateHosted(clients, null!, decoder));
        Assert.Throws<ArgumentNullException>("decoder", () => ProviderFactory.CreateHosted(clients, settings, null!));
    }

    [Fact]
    public async Task EmptyRequestsAndMissingCredentialsFailBeforeTransportAsync()
    {
        var services = new ServiceCollection();
        services.AddEmbeddingTransport();
        services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();
        await using var container = services.BuildServiceProvider();
        var provider = container.GetRequiredService<IEmbeddingProvider>();
        var space = new VectorSpace(OpenAiOptions.SMALL, 256);
        await Assert.ThrowsAsync<ArgumentException>(() => provider.GenerateBatchAsync(space, [], default));
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GenerateAsync(space, "Leeds", default));
        Assert.Contains(OpenAiOptions.KEY, missing.Message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GenerateAsync(space, "Leeds", new CancellationToken(true)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => provider.GenerateBatchAsync(null!, ["Leeds"], default));
        await Assert.ThrowsAsync<ArgumentNullException>(() => provider.GenerateBatchAsync(space, null!, default));
        var mixed = await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.GenerateBatchAsync(space, ["Leeds", " "], default));
        Assert.Contains("non-empty", mixed.Message);
        var unsupported = await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.GenerateAsync(new("local", 2), "Leeds", default));
        Assert.Contains("supported", unsupported.Message);
    }

    [Fact]
    public async Task TransportStatusTakesPrecedenceOverPlausibleVectorsAsync()
    {
        await using var container = Build((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("""
                {"data":[{"index":0,"embedding":[1,0]}],"usage":{"prompt_tokens":0}}
                """)
        }));
        var provider = container.GetRequiredService<IEmbeddingProvider>();
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GenerateAsync(new(OpenAiOptions.SMALL, 2), "Leeds", default));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }

    [Fact]
    public async Task RequestOwnsItsInputsUntilDecodingCompletesAsync()
    {
        var labels = new List<string> { "Harbor Athletic", "York City" };
        async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken token)
        {
            labels.Clear();
            var content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var body = await content.ReadFromJsonAsync<JsonElement>(token);
            Assert.Equal(["Harbor Athletic", "York City"],
                body.GetProperty("input").EnumerateArray().Select(value => value.GetString()));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"data":[{"index":1,"embedding":[0,1]},{"index":0,"embedding":[1,0]}],"usage":{"prompt_tokens":4}}
                    """)
            };
        }
        await using var container = Build(RespondAsync);
        var provider = container.GetRequiredService<IEmbeddingProvider>();
        var result = await provider.GenerateBatchAsync(new(OpenAiOptions.SMALL, 2), labels, default);
        Assert.Equal(4, result.InputTokens);
        Assert.Equal([1f, 0f], result.Vectors[0]);
        Assert.Equal([0f, 1f], result.Vectors[1]);
    }

    [Theory]
    [InlineData("custom", 2, "York City")]
    [InlineData("text-embedding-3-small", 1537, "York City")]
    [InlineData("text-embedding-3-large", 3073, "York City")]
    [InlineData("text-embedding-3-small", 256, " ")]
    public async Task InvalidInputFailsBeforeTransportAsync(string model, int width, string label)
    {
        await using var container = Build((_, _) => throw new InvalidOperationException("Unexpected HTTP call."));
        var provider = container.GetRequiredService<IEmbeddingProvider>();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.GenerateBatchAsync(new(model, width), [label], default));
    }

    [Fact]
    public async Task CallerCancellationReachesPendingTransportAsync()
    {
        using var source = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> WaitAsync(HttpRequestMessage request, CancellationToken token)
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Transport completed without cancellation.");
        }
        await using var container = Build(WaitAsync);
        var provider = container.GetRequiredService<IEmbeddingProvider>();
        var pending = provider.GenerateAsync(new(OpenAiOptions.LARGE, 256), "York City", source.Token);
        await entered.Task.WaitAsync(_deadline);
        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(_deadline));
    }

    private static ServiceProvider Build(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    {
        var services = new ServiceCollection();
        services.AddOpenAiAccess("test-key");
        services.AddEmbeddingTransport();
        services.AddHttpClient(nameof(OpenAiProvider))
            .ConfigurePrimaryHttpMessageHandler(() => new EmbeddingHandler(send));
        services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();
        return services.BuildServiceProvider();
    }

    private static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
}
