using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using Playground;
using Playground.Models.Embedding;

using SealVector.Client;
using SealVector.Models.Analysis;
using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Playground;

[Trait("Category", "Integration")]
public sealed class AnalysisRouteTests
{
    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public async Task LocalSearchAndAnalysisUseTheSameActiveSquadsAsync(IndexType strategy)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new(new(EmbeddingSettings.LOCAL_MODEL, 64), Index: strategy));
        var senior = new Dictionary<string, string> { ["age"] = "Senior" };
        Document[] records =
        [
            new("mun", "United"),
            new("mun-19", "Manchester United U19", new Dictionary<string, string> { ["age"] = "U19" }),
            new("lee", "Leeds United", senior),
            new("mun", "Manchester United", senior)
        ];
        Assert.Equal(0, await client.UpsertAsync("clubs", records));
        var query = new SearchRequest(" MANCHESTER UNITED ", TopK: 5, Filter: senior, Probes: 3);
        var response = await client.SearchAsync("clubs", query);
        Assert.Equal(0, response.Tokens);
        Assert.Equal(["mun", "lee"], response.Hits.Select(hit => hit.Id));
        Assert.Equal(1, response.Hits[0].Score, 6);
        var points = await http.GetFromJsonAsync<MapPoint[]>("/api/collections/clubs/projection");
        Assert.NotNull(points);
        Assert.Equal(["lee", "mun", "mun-19"], points.Select(p => p.Id).Order(StringComparer.Ordinal));
        var results = await http.GetFromJsonAsync<Measurement[]>("/api/collections/clubs/benchmarks");
        Assert.NotNull(results);
        Assert.Equal(1, results.Single(r => r.Variant == "Flat").Recall);
        Assert.All(results, result => Assert.InRange(result.Recall, 0, 1));
        Assert.Equal(3, (await client.ListAsync()).Single(c => c.Name == "clubs").Count);
        Assert.Equal("Manchester United", (await client.GetAsync("clubs", "mun")).Text);
    }

    [Fact]
    public async Task ExplanationUsesTheOriginalQueryAndKeepsTheProjectionTransientAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new(new("custom", 2)));
        await client.UpsertAsync("clubs", [new("query", "York", Vector: [1, 0])]);
        var request = new SearchRequest(Vector: [3, 4]);
        Assert.Null((await client.SearchAsync("clubs", request)).Explanation);
        var result = await client.SearchAsync("clubs", request with { Explain = true });
        var trace = Assert.IsType<SearchExplanation>(result.Explanation);
        Assert.Equal([3f, 4f], trace.Query.ToArray());
        Assert.Equal(0, trace.HybridMs);
        Assert.Equal(result.SearchMs, trace.VectorMs);
        Assert.Equal(0.6, Assert.Single(result.Hits).Score, 6);
        const string PATH = "/api/collections/clubs/projection";
        using var projected = await http.PostAsJsonAsync(PATH, trace.Query);
        var map = await projected.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var club = Assert.Single(map.GetProperty("points").EnumerateArray());
        Assert.Equal("query", club.GetProperty("id").GetString());
        Assert.NotEqual(club.GetProperty("x").GetDouble(), map.GetProperty("query").GetProperty("x").GetDouble());
        Assert.Single((await http.GetFromJsonAsync<MapPoint[]>(PATH))!);
        using var invalid = await http.PostAsJsonAsync(PATH, new[] { 1 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var ranked = await client.SearchAsync("teams", new SearchRequest("Man Utd") { Explain = true, Hybrid = true });
        Assert.Equal(256, ranked.Explanation!.Query.Length);
        Assert.Equal(ranked.SearchMs, ranked.Explanation.VectorMs + ranked.Explanation.HybridMs, 6);
        Assert.Equal(0, ranked.Tokens);
    }

    [Theory]
    [InlineData("projection")]
    [InlineData("benchmarks")]
    public async Task MissingAndEmptyCollectionsRemainDistinctAsync(string operation)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var path = "/api/collections/clubs/" + operation;
        using var missing = await http.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await new VectorClient(http).CreateAsync("clubs", new(new("custom", 2)));
        using var empty = await http.GetAsync(path);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }
}
