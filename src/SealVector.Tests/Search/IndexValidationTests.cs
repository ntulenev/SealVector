using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class IndexValidationTests
{
    [Theory]
    [InlineData(1, 64, 32)]
    [InlineData(513, 513, 32)]
    [InlineData(8, 7, 32)]
    [InlineData(8, 8, 0)]
    public void InvalidGraphSettingsFailAtCreation(int degree, int construction, int search)
    {
        var spec = new CollectionSpec(new("football", 2), Index: IndexType.Hnsw, M: degree,
            EfConstruction: construction, EfSearch: search);
        Assert.Throws<ArgumentException>(() => new VectorIndex(spec));
    }

    [Fact]
    public void RejectsUnknownAlgorithmsBeforeRanking()
    {
        var spec = new CollectionSpec(new("football", 2));
        var unknown = (DistanceMetric)99;
        Assert.Throws<ArgumentException>(() => new VectorIndex(spec with { Metric = unknown }));
        Assert.Throws<ArgumentException>(() => new VectorIndex(spec with { Index = (IndexType)99 }));
        Assert.Throws<ArgumentException>(() => VectorMath.Score([1, 0], [1, 0], unknown));
        VectorRecord[] clubs = [new("mun", "Manchester United", [1, 0])];
        Assert.Throws<ArgumentOutOfRangeException>(() => new PackedIndex(clubs, (Precision)99, spec.Metric));
    }

    [Fact]
    public void Int8PreservesZeroRowsAndDoesNotReusePreviousCoordinates()
    {
        VectorRecord[] clubs = [new("mun", "Manchester United", [1, 2]), new("lee", "Leeds United", [0, 0])];
        var packed = new PackedIndex(clubs, Precision.Int8, DistanceMetric.Euclidean);
        var nearest = Assert.Single(packed.Search([0, 0], 1));
        Assert.Equal("lee", nearest.Id);
        Assert.Equal(0, nearest.Score);
        Assert.Throws<ArgumentException>(() => new PackedIndex(clubs, Precision.Int8, DistanceMetric.Cosine));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AllScansRejectMissingRowsAtTheInputBoundary(int missing)
    {
        VectorRecord[] rows = [new("mun", "Manchester United", [1, 0]), new("lee", "Leeds United", [0, 1])];
        rows[missing] = null!;
        Assert.Throws<ArgumentNullException>(() => FlatIndex.Search(rows, [1, 0], 1));
        Assert.Throws<ArgumentNullException>(() => new PackedIndex(rows, Precision.Int8, DistanceMetric.Cosine));
        var index = new VectorIndex(new(new("football", 2)));
        Assert.Throws<ArgumentNullException>(() => index.UpsertBatch(rows));
        Assert.Empty(index.Snapshot());
    }

    [Fact]
    public void CatalogAcceptsExactlyTheMaximumNameLength()
    {
        var name = new string('a', 64);
        Assert.Equal(name, new CollectionName(name).Value);
        Assert.Throws<ArgumentException>(() => new CollectionName(name + "s"));
    }
}
