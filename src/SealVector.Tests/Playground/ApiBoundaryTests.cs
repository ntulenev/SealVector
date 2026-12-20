using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Playground;

using SealVector.Abstractions.Embeddings;
using SealVector.Client;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Tests.Embeddings;

namespace SealVector.Tests.Playground;

[Trait("Category", "Integration")]
public sealed class ApiBoundaryTests
{
    [Fact]
    public async Task ConflictsAndMissingResourcesLeaveTheOriginalCollectionIntactAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = application.WithWebHostBuilder(builder =>
            builder.UseSetting("EnableOpenAI", "false"));
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        var labels = await http.GetFromJsonAsync<string[]>("/api/labels");
        Assert.Contains("Manchester United", labels!);
        var before = (await client.ListAsync()).Single(c => c.Name == "teams");
        var conflict = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.CreateAsync("teams", new(new("other", 2))));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var missing = "club + 1/?#";
        var get = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("teams", missing));
        var delete = await Assert.ThrowsAsync<HttpRequestException>(() => client.DeleteAsync("teams", missing));
        var drop = await Assert.ThrowsAsync<HttpRequestException>(() => client.DropAsync("missing"));
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, drop.StatusCode);
        Assert.Equal(before, (await client.ListAsync()).Single(c => c.Name == "teams"));
        var provider = factory.Services.GetRequiredService<IEmbeddingProvider>();
        await Assert.ThrowsAsync<ArgumentException>(() => provider.GenerateBatchAsync(before.Spec.Space, [], default));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.GenerateBatchAsync(before.Spec.Space, ["Man Utd", " "], default));
    }

    [Fact]
    public async Task SdkPreservesNonDefaultSettingsAndWireResponsesOmitOptionalEvidenceAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var client = new VectorClient(http);
        var spec = new CollectionSpec(new("football", 2), DistanceMetric.DotProduct, IndexType.Hnsw,
            Clusters: 5, NProbe: 3, M: 7, EfConstruction: 31, EfSearch: 17);
        await client.CreateAsync("clubs", spec);
        Assert.Equal(spec, (await client.ListAsync()).Single(c => c.Name == "clubs").Spec);
        await client.UpsertAsync("clubs", [new("lee", "Leeds", Vector: [1, 0])]);
        using var response = await http.PostAsJsonAsync("/api/collections/clubs/search",
            new { vector = new[] { 1, 0 } });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.False(body.TryGetProperty("cacheHit", out _));
        Assert.False(body.TryGetProperty("explanation", out _));
        Assert.False(body.GetProperty("hits")[0].TryGetProperty("hybrid", out _));
    }

    [Fact]
    public async Task SdkRejectsNullSuccessPayloadsAsync()
    {
        using var http = new HttpClient(new EmbeddingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null") })))
        {
            BaseAddress = new Uri("https://sports.invalid/")
        };
        var client = new VectorClient(http);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.ListAsync());
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetAsync("teams", "mun"));
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SearchAsync("teams", new("Man Utd")));
    }
}
