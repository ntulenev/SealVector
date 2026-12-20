using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Persistence.Snapshots;

namespace SealVector.Persistence.Tests;

[Trait("Category", "Unit")]
public sealed class IndexCacheTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(33)]
    public void InvalidGraphLevelsAreRejectedBeforeAllocatingLayers(int level)
    {
        var index = CreateIndex(IndexType.Hnsw);
        using var reader = new BinaryReader(new MemoryStream(BitConverter.GetBytes(level)));
        Assert.Throws<InvalidDataException>(() => IndexCache.Restore(reader, index));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void ListSizeMustFitTheNumberOfStoredRows(int count)
    {
        var index = CreateIndex(IndexType.Ivf);
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write(1f);
        writer.Write(count);
        data.Position = 0;
        using var reader = new BinaryReader(data);
        Assert.Throws<InvalidDataException>(() => IndexCache.Restore(reader, index));
    }

    [Theory]
    [InlineData(IndexType.Hnsw)]
    [InlineData(IndexType.Ivf)]
    public void CacheRoundTripConsumesExactlyOneGeneration(IndexType type)
    {
        var index = CreateIndex(type);
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        IndexCache.Write(writer, index.Spec, index.Snapshot());
        data.Position = 0;
        using var reader = new BinaryReader(data);
        IndexCache.Restore(reader, index);
        Assert.Equal("lee", Assert.Single(index.SearchVector([1], 1)).Id);
        writer.Write(1);
        data.Position = 0;
        Assert.Throws<InvalidDataException>(() => IndexCache.Restore(reader, index));
    }

    private static VectorIndex CreateIndex(IndexType type)
    {
        var index = new VectorIndex(new(new("clubs", 1), Index: type));
        index.UpsertVector(new("lee", "Leeds", [1]));
        return index;
    }
}
