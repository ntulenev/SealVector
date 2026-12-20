using System.Collections.Immutable;
using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using Playground;
using Playground.Models.Embedding;

using SealVector.Client;
using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Search;

public sealed class HybridSearchTests
{
    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(DistanceMetric.Cosine, 1, 0.6)]
    [InlineData(DistanceMetric.DotProduct, 2, 1)]
    [InlineData(DistanceMetric.Euclidean, 0, 1)]
    public void LexicalEvidenceCanPromoteAWeakerVectorWithoutAlteringScores(DistanceMetric metric,
        double strongest, double other)
    {
        var attributes = ImmutableDictionary<string, string>.Empty;
        Hit[] hits =
        [
            new("lee", "Leeds", attributes, strongest),
            new("y2", "York", attributes, other),
            new("y1", "YORK!", attributes, other)
        ];
        var match = Assert.Single(HybridRanking.Rank("York", hits, metric, 1));
        Assert.Equal("y1", match.Id);
        Assert.Equal(other, match.Score);
        var evidence = Assert.IsType<HybridEvidence>(match.Hybrid);
        Assert.Equal(1, evidence.Lexical);
        Assert.Equal((1 + evidence.Vector) / 2, evidence.Combined);
        Assert.All(hits, hit => Assert.Null(hit.Hybrid));
        Assert.Throws<ArgumentOutOfRangeException>(() => HybridRanking.Rank("York", hits, (DistanceMetric)99, 1));
        Assert.Equal(0, HybridRanking.Lexical("York", new string('a', 257)));
        Assert.Equal(0, HybridRanking.Lexical(new string('a', 257), "York"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task FixtureResolutionSeparatesReturnLegsAndCupGamesAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("events", new(new(EmbeddingSettings.LOCAL_MODEL, 64)));
        var json = await File.ReadAllTextAsync(Path.Join(AppContext.BaseDirectory, "events.json"));
        var fixtures = JsonSerializer.Deserialize<Document[]>(json, JsonSerializerOptions.Web)!;
        await client.UpsertAsync("events", fixtures);
        var attributes = new Dictionary<string, string>
        {
            ["home"] = "york",
            ["away"] = "harbor",
            ["competition"] = "cup",
            ["kickoff"] = "2027-03-09T19:00Z"
        };
        var query = new SearchRequest("York v Harbor", Filter: attributes) { Hybrid = true };
        Assert.Equal("cup-1", Assert.Single((await client.SearchAsync("events", query)).Hits).Id);
        attributes["competition"] = "league";
        Assert.Empty((await client.SearchAsync("events", query)).Hits);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public async Task ClientReranksBeyondTopKAfterHardFiltersAsync(IndexType index)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new(new(EmbeddingSettings.LOCAL_MODEL, 64), Index: index));
        var senior = new Dictionary<string, string> { ["age"] = "Senior" };
        await client.UpsertAsync("clubs", [new("academy", "York"), new("senior", "York", senior)]);
        var york = (await client.GetAsync("clubs", "senior")).Vector!;
        var weaker = york.ToArray();
        weaker[0] += 1;
        await client.UpsertAsync("clubs", [new("lee", "Leeds", senior, york), new("senior", "York", senior, weaker)]);
        var query = new SearchRequest("York", TopK: 1, Filter: senior, Probes: 8);
        var first = Assert.Single((await client.SearchAsync("clubs", query)).Hits);
        Assert.Equal("lee", first.Id);
        Assert.Null(first.Hybrid);
        var hybrid = query with { Hybrid = true };
        var match = Assert.Single((await client.SearchAsync("clubs", hybrid)).Hits);
        Assert.Equal("senior", match.Id);
        Assert.Equal(1, match.Hybrid!.Lexical);
        Assert.True(match.Score < first.Score);
        foreach (var invalid in new[] { hybrid with { TopK = 101 }, hybrid with { Text = null, Vector = york } })
        {
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.SearchAsync("clubs", invalid));
            Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        }
    }
}
