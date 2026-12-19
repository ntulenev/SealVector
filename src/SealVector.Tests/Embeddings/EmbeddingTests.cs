using Microsoft.Extensions.DependencyInjection;

using SealVector.Embeddings;

namespace SealVector.Tests;

public sealed class EmbeddingTests
{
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
