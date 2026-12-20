using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Playground;
using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Embedding;
using Playground.Infrastructure.Fixtures;

using SealVector.Abstractions.Embeddings;
using SealVector.Client;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Tests.Embeddings;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Playground;

public sealed class ImportTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task MinimalCollectionRequestsKeepIndexDefaultsAndEnforceWidthBeforeCreationAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        using var valid = await http.PutAsJsonAsync("/api/collections/clubs",
            new { space = new { model = "team", dimensions = 8192 } });
        Assert.Equal(HttpStatusCode.NoContent, valid.StatusCode);
        using var invalid = await http.PutAsJsonAsync("/api/collections/goalkeepers",
            new { space = new { model = "team", dimensions = 8193 } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var collections = await new VectorClient(http).ListAsync();
        Assert.Equal(new CollectionSpec(new("team", 8192)), collections.Single(c => c.Name == "clubs").Spec);
        Assert.DoesNotContain(collections, c => c.Name == "goalkeepers");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ValidatesTheWholeRequestBeforeContactingAProviderAsync()
    {
        var provider = ProviderFactory.Create(out var recorder);
        await using var app = new WebApplicationFactory<PlaygroundHost>();
        await using var custom = app.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IEmbeddingProvider>(provider)));
        using var http = custom.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new CollectionSpec(new("test", 2)));
        var bad = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.UpsertAsync("clubs", [new("a", "United"), new("b", "City", Vector: [0])]));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var invalid = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchAsync("clubs", new("Leeds", Probes: 0)));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Null(recorder.Last);
        Assert.Equal(0, (await client.ListAsync()).Single(c => c.Name == "clubs").Count);
        var tokens = await client.UpsertAsync("clubs",
            [new("a", "Leeds"), new("b", "City", Vector: [0, 1]), new("c", "United")]);
        Assert.Equal(3, tokens);
        Assert.Equal(["Leeds", "United"], recorder.Inputs);
        var listed = await http.GetFromJsonAsync<Document[]>("/api/collections/clubs/records");
        Assert.NotNull(listed);
        Assert.Equal(["a", "b", "c"], listed.Select(d => d.Id).Order());
        Assert.All(listed, document => Assert.Null(document.Vector));
        var first = await client.GetAsync("clubs", "a");
        var second = await client.GetAsync("clubs", "b");
        var third = await client.GetAsync("clubs", "c");
        Assert.Equal([1f, 5f], Assert.IsType<float[]>(first.Vector));
        Assert.Equal([0f, 1f], Assert.IsType<float[]>(second.Vector));
        Assert.Equal([1f, 6f], Assert.IsType<float[]>(third.Vector));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CapturedLabelsStayLocalAndPositionsArePreservedAsync()
    {
        var hosted = ProviderFactory.Create(out var remoteCalls);
        var local = ProviderFactory.Create(out var localCalls);
        var space = new VectorSpace("text-embedding-3-small", 256);
        var services = new ServiceCollection();
        services.AddSingleton<ICapturedEmbeddings, CapturedEmbeddings>();
        services.AddKeyedSingleton(TrigramProvider.MODEL, local);
        services.AddKeyedSingleton(SportsProvider.HOSTED, hosted);
        services.AddSingleton<IEmbeddingProvider, SportsProvider>();
        await using var container = services.BuildServiceProvider();
        var router = container.GetRequiredService<IEmbeddingProvider>();
        var batch = await router.GenerateBatchAsync(space, ["Man Utd", "York", "Leeds United", "Spurs"], default);
        Assert.Equal(["York", "Spurs"], remoteCalls.Inputs);
        Assert.Null(localCalls.Last);
        Assert.Equal(4, batch.Vectors[1][^1]);
        Assert.Equal(5, batch.Vectors[3][^1]);
        Assert.NotEqual(batch.Vectors[0], batch.Vectors[2]);
        var cached = batch.Vectors[0][0];
        batch.Vectors[0][0] = 100;
        var replay = await router.GenerateBatchAsync(space, ["Man Utd"], default);
        Assert.Equal(cached, replay.Vectors[0][0]);
        Assert.Equal(0, replay.InputTokens);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task InvalidProviderResultsDoNotCommitEvenExplicitVectorsAsync()
    {
        var teams = new VectorCollection(new(new("test", 2)));
        var provider = ProviderFactory.Create(out _, new EmbeddingBatch([], 0));
        VectorInput[] rows = [new(new("a"), "United"), new(new("b"), "City", vector: [1, 0])];
        await Assert.ThrowsAsync<InvalidDataException>(() => teams.UpsertBatchAsync(provider, rows));
        Assert.Empty(teams.Snapshot());
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task SuppliedCoordinatesAndAttributesAreFrozenAtInputAsync()
    {
        var teams = new VectorCollection(new(new("test", 2)));
        float[] vector = [1, 0];
        var metadata = new Dictionary<string, string> { ["age"] = "Senior" };
        var input = new VectorInput(new("mun"), "United", metadata, vector);
        metadata.Clear();
        vector[0] = 0;
        var provider = ProviderFactory.Create(out var recorder);
        Assert.Equal(0, await teams.UpsertBatchAsync(provider, [input]));
        Assert.Null(recorder.Last);
        Assert.Equal("Senior", teams.Get("mun")!.Metadata["age"]);
        Assert.Equal(1, teams.Get("mun")!.Vector[0]);
    }
}
