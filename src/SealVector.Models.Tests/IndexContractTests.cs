using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Models.Tests;

[Trait("Category", "Unit")]
public sealed class IndexContractTests
{
    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public void RebuildAndDeletionPreserveTypedRecordIdentity(IndexType type)
    {
        var index = new VectorIndex(new(new("clubs", 2), Index: type));
        index.Rebuild();
        var limits = new SearchLimits(new(2), new(2), new(4));
        Assert.Empty(index.Search([1, 0], limits));
        var input = new VectorInput(new("mun"), "United", vector: [1, 0]);
        index.UpsertVector(input.Materialize());
        index.Rebuild();
        var row = Assert.Single(index.Search([1, 0], limits));
        Assert.Equal(input.Id.Value, row.Id);
        Assert.True(index.Delete(input.Id));
        Assert.Empty(index.Search([1, 0], limits));
    }

    [Fact]
    public void InvalidAttributesAndMissingEmbeddingFailAtTheDomainBoundary()
    {
        var input = new VectorInput(new("mun"), "United");
        Assert.Throws<ArgumentException>(() => input.Materialize());
        var invalid = new Dictionary<string, string> { [" "] = "England" };
        Assert.Throws<ArgumentException>(() => new VectorInput(new("mun"), "United", invalid));
        Assert.Throws<ArgumentException>(() => new CollectionName("club?"));
        Assert.Throws<ArgumentException>(() => new CollectionName(new string('a', 65)));
    }
}
