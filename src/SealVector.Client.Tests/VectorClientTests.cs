using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Client.Tests;

[Trait("Category", "Unit")]
public sealed class VectorClientTests
{
    [Fact]
    public async Task NullResponsesCannotMasqueradeAsEmptyResultsAsync()
    {
        using var handler = new ClubHandler("null", "null", "null");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://clubs.test/") };
        var client = new VectorClient(http);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.ListAsync());
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetAsync("clubs", "a"));
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SearchAsync("clubs", new("Leeds")));
    }

    [Fact]
    public async Task MapsDocumentsEvidenceAndEscapedKeysWithoutAnHttpServerAsync()
    {
        const string LIST = """[{"name":"clubs","spec":{"space":{"model":"team","dimensions":2}},"count":1}]""";
        const string RANKING = """
            {"hits":[{"id":"mun","text":"United","metadata":{},"score":1,"hybrid":{"combined":0.8}},
            {"id":"lee","text":"Leeds","metadata":{},"score":0.5}],"cacheHit":true,"explanation":{"query":[1,0]}}
            """;
        using var handler = new ClubHandler("", "1", LIST, """{"id":"a&b","text":"United"}""", RANKING,
            """{"hits":[]}""", "", "");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://clubs.test/") };
        var client = new VectorClient(http);
        var spec = new CollectionSpec(new("team", 2));
        await client.CreateAsync("clubs", spec);
        Assert.Equal(1, await client.UpsertAsync("clubs", [new("a&b", "United")]));
        var collection = Assert.Single(await client.ListAsync());
        Assert.Equal("clubs", collection.Name);
        Assert.Equal(spec, collection.Spec);
        Assert.Equal("a&b", (await client.GetAsync("clubs", "a&b")).Id);
        var result = await client.SearchAsync("clubs", new("Man Utd") { Explain = true, Hybrid = true });
        Assert.True(result.CacheHit);
        Assert.Equal(EmbeddingSource.Unspecified, result.Source);
        Assert.Equal(0, result.EmbeddingMs);
        Assert.Equal(0, result.SearchMs);
        Assert.Equal(0.8, result.Hits[0].Hybrid!.Combined);
        Assert.Null(result.Hits[1].Hybrid);
        Assert.Equal([1f, 0f], result.Explanation!.Query.ToArray());
        Assert.Null((await client.SearchAsync("clubs", new("Town"))).Explanation);
        await client.DeleteAsync("clubs", "a&b");
        await client.DropAsync("clubs");
        Assert.Equal("GET /api/collections/clubs/record?id=a%26b", handler.Calls[3]);
        Assert.Equal("DELETE /api/collections/clubs/record?id=a%26b", handler.Calls[6]);
        Assert.Equal("DELETE /api/collections/clubs", handler.Calls[7]);
    }
}
