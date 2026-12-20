using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Playground;

using SealVector.Client;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Playground;

[Trait("Category", "Integration")]
public sealed class ApiTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EmbeddingCapabilitiesRespectHostAndVectorSpaceAsync(bool enabled)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = application.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("EnableOpenAI", enabled.ToString());
            builder.UseSetting("OPENAI_API_KEY", "test-only");
        });
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        await client.CreateAsync("clubs", new CollectionSpec(new("text-embedding-3-small", 512)));
        await client.CreateAsync("local", new CollectionSpec(new("local-trigrams", 256)));
        await client.CreateAsync("custom", new CollectionSpec(new("custom", 2)));
        const string API = "/api/collections/";
        var response = await http.GetStringAsync(API + "teams/embedding");
        Assert.DoesNotContain("test-only", response);
        Assert.Equal(new EmbeddingInfo(enabled, true), await http.GetFromJsonAsync<EmbeddingInfo>(
            API + "teams/embedding"));
        Assert.Equal(new EmbeddingInfo(enabled, false), await http.GetFromJsonAsync<EmbeddingInfo>(
            API + "clubs/embedding"));
        foreach (var name in new[] { "local", "custom" })
        {
            Assert.Equal(new EmbeddingInfo(false, false), await http.GetFromJsonAsync<EmbeddingInfo>(
                API + name + "/embedding"));
        }
        using var missing = await http.GetAsync(API + "missing/embedding");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task HttpClientMatchesEmbeddedAndRejectsBadWidthAsync()
    {
        await using var factory = new WebApplicationFactory<PlaygroundHost>();
        using var http = factory.CreateClient();
        var client = new VectorClient(http);
        var spec = new CollectionSpec(new("custom", 2));
        var collection = new VectorCollection(spec);
        await client.CreateAsync("clubs", spec);
        var rows = new Document[] { new("a", "United", null, [1, 0]), new("b", "Leeds", null, [1, 1]) };
        collection.UpsertBatch(rows.Select(r => new VectorRecord(r.Id, r.Text, r.Vector)));
        await client.UpsertAsync("clubs", rows);
        var hits = await client.SearchAsync("clubs", new(Vector: [1, 0]));
        Assert.Equal(0d, hits.EmbeddingMs);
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
