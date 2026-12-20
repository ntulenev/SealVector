using SealVector.Abstractions.Snapshots;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Storage;

namespace SealVector.Tests.Snapshots;

[Trait("Category", "Unit")]
public sealed class EmbeddedSnapshotTests : ISnapshotStore
{
    [Fact]
    public void EmbeddedAdapterRestoresAnIndependentCollection()
    {
        var original = new VectorCollection(new CollectionSpec(new("sports", 2)));
        original.UpsertVector(new("mun", "United", [1, 0]));
        var name = new CollectionName("clubs");
        SnapshotStore.SaveTo(this, name, original);
        original.Delete("mun");
        var restored = SnapshotStore.LoadFrom(this, name);
        Assert.Equal("United", restored.Get("mun")!.Text);
        Assert.Equal(original.Spec, restored.Spec);
        Assert.Empty(original.Snapshot());
    }

    [Fact]
    public void LegacyEntryPointsValidateCollectionKeysBeforeOpeningFiles()
    {
        var teams = new VectorCollection(new CollectionSpec(new("sports", 2)));
        Assert.Throws<ArgumentException>(() => SnapshotStore.Save("sports", "../clubs", teams));
        Assert.Throws<ArgumentException>(() => SnapshotStore.Load("sports", "../clubs"));
    }

    void ISnapshotStore.Save(CollectionName name, VectorIndex collection)
    {
        _saved = new VectorIndex(collection.Spec);
        _saved.UpsertBatch(collection.Snapshot());
        _name = name;
    }

    VectorIndex ISnapshotStore.Load(CollectionName name)
    {
        Assert.Equal(_name, name);
        return _saved!;
    }

    private VectorIndex? _saved;
    private CollectionName? _name;
}
