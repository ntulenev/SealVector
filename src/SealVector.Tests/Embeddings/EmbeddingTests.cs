using Microsoft.Extensions.DependencyInjection;

using SealVector.Embeddings.Protocol;
using SealVector.Models.Embeddings;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Embeddings;

[Trait("Category", "Unit")]
public sealed class EmbeddingTests
{
    [Fact]
    public void RejectsMissingBatchesRowsAndInvalidUsageBeforeImport()
    {
        var space = new VectorSpace("football", 2);
        var batch = new EmbeddingBatch([[1, 0]], 1);
        Assert.Throws<InvalidDataException>(() => (batch with { InputTokens = -1 }).Validate(space, 1));
        Assert.Throws<InvalidDataException>(() => (batch with { Vectors = null! }).Validate(space, 1));
        Assert.Throws<InvalidDataException>(() => (batch with { Vectors = [null!] }).Validate(space, 1));
        Assert.Throws<InvalidDataException>(() => (batch with { Vectors = [[1]] }).Validate(space, 1));
    }

    [Fact]
    public async Task ZeroCostResponsesStillRequireEveryCoordinateToBeFiniteAsync()
    {
        using var host = TestHost.Build();
        var decoder = host.Services.GetRequiredService<IEmbeddingDecoder>();
        using var valid = new StringContent("""
            {"data":[{"index":0,"embedding":[1,0]}],"usage":{"prompt_tokens":0}}
            """);
        Assert.Equal(0, (await decoder.DecodeAsync(valid, 1, 2, default)).InputTokens);
        await Assert.ThrowsAsync<ArgumentNullException>(() => decoder.DecodeAsync(null!, 1, 2, default));
        using var overflow = new StringContent("""
            {"data":[{"index":0,"embedding":[1,1e100]}],"usage":{"prompt_tokens":0}}
            """);
        var bad = await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync(overflow, 1, 2, default));
        Assert.Contains("vector", bad.Message);
        using var empty = new StringContent("{}");
        var absent = await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync(empty, 1, 2, default));
        Assert.Contains("count", absent.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"data":[],"usage":{"prompt_tokens":0}}""")]
    [InlineData("""{"data":[{"index":0,"embedding":[1,0]}]}""")]
    [InlineData("""{"data":[{"index":0,"embedding":[1,0]}],"usage":{"prompt_tokens":-1}}""")]
    [InlineData("""{"data":[{"embedding":[1,0]}],"usage":{"prompt_tokens":1}}""")]
    [InlineData("""{"data":[{"index":0,"embedding":[1]}],"usage":{"prompt_tokens":1}}""")]
    [InlineData("""{"data":[{"index":0,"embedding":null}],"usage":{"prompt_tokens":1}}""")]
    public async Task RejectsMissingUsageAndMalformedCoordinatesAsync(string body)
    {
        using var content = new StringContent(body);
        using var host = TestHost.Build();
        var decoder = host.Services.GetRequiredService<IEmbeddingDecoder>();
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync(content, 1, 2, default));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    [InlineData(2, false)]
    public async Task RestoresOrderOrRejectsCorruptBatchAsync(int index, bool valid)
    {
        using var response = new StringContent($$$"""
            {"data":[{"index":1,"embedding":[0,1]},{"index":{{{index}}},"embedding":[1,0]}],"usage":{"prompt_tokens":7}}
            """);
        using var host = TestHost.Build();
        var decoder = host.Services.GetRequiredService<IEmbeddingDecoder>();
        if (!valid)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync(response, 2, 2, default));
            return;
        }
        var batch = await decoder.DecodeAsync(response, 2, 2, default);
        Assert.Equal(7, batch.InputTokens);
        Assert.Equal([1f, 0f], batch.Vectors[0]);
    }
}
