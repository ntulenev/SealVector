using SealVector.Collections;
using SealVector.Models.Search;
using SealVector.Tests.Embeddings;

namespace SealVector.Tests.Collections;

[Trait("Category", "Unit")]
public sealed class TextTests
{
    [Fact]
    public async Task UsesCollectionModelForWritesAndQueriesAndPropagatesCancellationAsync()
    {
        var provider = ProviderFactory.Create(out var recorder);
        var teams = new VectorCollection(new(new("local", 2)));
        Assert.Equal(3, await teams.UpsertAsync(provider, "mun", "Man Utd"));
        Assert.Equal(teams.Spec.Space, recorder.Last);
        var result = await teams.SearchAsync(provider, "Man Utd", 1);
        Assert.Equal(3, result.Tokens);
        Assert.Equal("mun", Assert.Single(result.Hits).Id);
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            teams.UpsertAsync(provider, "mun", "Leeds", token: source.Token));
        Assert.Equal("Man Utd", teams.Get("mun")!.Text);
    }

    [Fact]
    public void GraphCanRecoverASparseFilteredResult()
    {
        var teams = new VectorCollection(new(new("local", 2), DistanceMetric.Euclidean,
            IndexType.Hnsw, EfSearch: 1));
        var metadata = new Dictionary<string, string> { ["age"] = "U19" };
        teams.UpsertVector(new("a", "United", [1, 0]));
        teams.UpsertVector(new("b", "United U19", [0, 1], metadata));
        Assert.Equal("b", teams.SearchVector([1, 0], 1, metadata).Single().Id);
    }
}
