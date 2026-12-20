using System.Net.Http.Json;

using SealVector.Embeddings.Protocol;

namespace SealVector.Embeddings.Tests;

[Trait("Category", "Unit")]
public sealed class DecoderTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task RejectsNegativeUsageAndZeroVectorsAsync(int tokens)
    {
        using var payload = JsonContent.Create(new
        {
            data = new[] { new { index = 0, embedding = new[] { 0f, 0f } } },
            usage = new { prompt_tokens = tokens }
        });
        IEmbeddingDecoder decoder = DecoderFactory.Create();
        await Assert.ThrowsAsync<InvalidDataException>(() => decoder.DecodeAsync(payload, 1, 2, default));
    }
}
