using SealVector.Abstractions.Snapshots;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Persistence.Snapshots;
using SealVector.Storage;

namespace SealVector.Tests.Snapshots;

[Trait("Category", "Integration")]
public sealed class StorageBoundaryTests
{
    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public void TypedAndEmbeddedStoresExchangeSnapshots(IndexType type)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            ISnapshotStore store = new FileSnapshotStore(folder.FullName);
            var name = new CollectionName("teams");
            var index = new VectorIndex(new CollectionSpec(new("sports", 2), Index: type));
            index.UpsertVector(new("mun", "Manchester United", [1, 0]));
            store.Save(name, index);
            var embedded = SnapshotStore.Load(folder.FullName, name.Value);
            embedded.UpsertVector(new("lee", "Leeds United", [0, 1]));
            SnapshotStore.Save(folder.FullName, name.Value, embedded);
            var loaded = store.Load(name);
            Assert.Equal(1, index.Count);
            Assert.Equal(2, loaded.Count);
            Assert.Equal("lee", loaded.SearchVector([0, 1], 1).Single().Id);
            Assert.Equal("Manchester United", loaded.Get(new RecordId("mun"))!.Text);
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
