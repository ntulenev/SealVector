using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace SealVector.Abstractions.Tests;

[Trait("Category", "Unit")]
public sealed class EmbeddingContractTests : IEmbeddingProvider
{
    [Fact]
    public async Task SingleLabelUsesTheBatchContractWithoutNormalizingOrDroppingCancellationAsync()
    {
        IEmbeddingProvider provider = this;
        using var source = new CancellationTokenSource();
        var result = await provider.GenerateAsync(new("clubs", 2), " Man Utd ", source.Token);
        Assert.Equal(source.Token, _token);
        Assert.Equal(1, result.InputTokens);
    }

    Task<EmbeddingBatch> IEmbeddingProvider.GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        Assert.Equal(new VectorSpace("clubs", 2), space);
        Assert.Equal(" Man Utd ", Assert.Single(texts));
        _token = token;
        return Task.FromResult(new EmbeddingBatch([[1, 0]], 1));
    }

    private CancellationToken _token;
}
