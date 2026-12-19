namespace SealVector.Tests;

[Trait("Category", "Architecture")]
public sealed class DomainTests
{
    [Fact]
    public void IndexMutationsRequireRecordKeysAndPreserveSnapshots()
    {
        var index = new VectorIndex(new CollectionSpec(new("sports", 2)));
        var key = new RecordId("mun");
        index.UpsertVector(new VectorRecord(key.Value, "Manchester United", [1, 0]));
        var saved = index.Snapshot();
        Assert.Equal(key, index.Get(key)!.Key);
        Assert.True(index.Delete(key));
        Assert.Null(index.Get(key));
        Assert.Equal(key, Assert.Single(saved).Key);
        Assert.Equal(typeof(RecordId), Assert.Single(typeof(VectorIndex).GetMethod("Delete")!.GetParameters())
            .ParameterType);
    }

    [Fact]
    public void EmbeddedPackageForwardsExistingModelAndProviderTypes()
    {
        var embedded = typeof(VectorCollection).Assembly;
        foreach (var type in new[] { typeof(CollectionSpec), typeof(VectorSpace), typeof(RecordId), typeof(VectorInput),
            typeof(VectorRecord), typeof(IEmbeddingProvider), typeof(Hit), typeof(Comparison), typeof(VectorMath) })
        {
            Assert.Contains(type, embedded.GetForwardedTypes());
        }
        Assert.Equal("SealVector.Models", typeof(VectorIndex).Assembly.GetName().Name);
        Assert.Equal("SealVector.Abstractions", typeof(IEmbeddingProvider).Assembly.GetName().Name);
    }
}
