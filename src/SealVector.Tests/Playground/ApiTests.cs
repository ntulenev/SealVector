using Microsoft.AspNetCore.Mvc.Testing;

using SealVector.Client;

namespace SealVector.Tests;

public sealed class ApiTests
{
    [Fact]
    public async Task HttpClientMatchesEmbeddedAndRejectsBadWidthAsync()
    {
        await using var factory = new WebApplicationFactory<Playground.PlaygroundHost>();
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        var spec = new CollectionSpec(new("custom", 2));
        var collection = new VectorCollection(spec);
        await client.CreateAsync("clubs", spec);
        var rows = new Document[] { new("a", "United", null, [1, 0]), new("b", "Leeds", null, [1, 1]) };
        collection.UpsertBatch(rows.Select(r => new VectorRecord(r.Id, r.Text, r.Vector)));
        await client.UpsertAsync("clubs", rows);
        var hits = await client.SearchAsync("clubs", new(Vector: [1, 0]));
        Assert.Equal(collection.SearchVector([1, 0], 5).Select(x => (x.Id, x.Score)),
            hits.Hits.Select(x => (x.Id, x.Score)));
        Assert.Equal("United", (await client.GetAsync("clubs", "a")).Text);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchAsync("clubs", new(Vector: [0])));
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, error.StatusCode);
        await client.DeleteAsync("clubs", "b");
        await client.DropAsync("clubs");
        Assert.DoesNotContain(await client.ListAsync(), c => c.Name == "clubs");
        var demo = await client.SearchAsync("teams", new("Man Utd"));
        Assert.Equal("mun", demo.Hits[0].Id);
        Assert.Equal(0, demo.Tokens);
    }
}
