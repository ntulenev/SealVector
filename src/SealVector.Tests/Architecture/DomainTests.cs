using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Tests.Architecture;

[Trait("Category", "Architecture")]
public sealed class DomainTests
{
    [Fact]
    public void IndexMutationsRequireRecordKeysAndPreserveSnapshots()
    {
        var index = new VectorIndex(new CollectionSpec(new("sports", 2)));
        var key = new RecordId("mun");
        var input = new VectorInput(key, "Manchester United", vector: [1, 0]);
        index.UpsertVector(input.Materialize());
        Assert.Throws<ArgumentException>(() => new VectorInput(key, "United").Materialize());
        var saved = index.Snapshot();
        Assert.Equal(key, index.Get(key)!.Key);
        Assert.True(index.Delete(key));
        Assert.Null(index.Get(key));
        Assert.Equal(key, Assert.Single(saved).Key);
        Assert.Equal(typeof(RecordId), Assert.Single(typeof(VectorIndex).GetMethod("Delete")!.GetParameters())
            .ParameterType);
    }

    [Fact]
    public void ApplicationPortsExposeTypedDataOnly()
    {
        var contracts = typeof(IIndexLookup).Assembly.GetExportedTypes();
        Assert.All(contracts, type => Assert.True(type.IsInterface));
        var methods = contracts.SelectMany(type => type.GetMethods());
        foreach (var method in methods)
        {
            var parameters = method.GetParameters();
            if (method.DeclaringType != typeof(IEmbeddingProvider) && parameters.Length > 0)
            {
                var key = method.DeclaringType == typeof(IEmbeddingDirectory)
                    ? typeof(VectorSpace) : typeof(CollectionName);
                Assert.Equal(key, parameters[0].ParameterType);
            }
            Assert.DoesNotContain(parameters, p => p.ParameterType == typeof(string)
                && method.DeclaringType != typeof(IEmbeddingProvider));
        }
    }

    [Fact]
    public void EmbeddedApiUsesDomainAndProviderContracts()
    {
        Assert.Equal("SealVector", typeof(VectorCollection).Assembly.GetName().Name);
        Assert.Equal("SealVector.Models.Collections", typeof(VectorIndex).Namespace);
        Assert.Equal("SealVector.Abstractions.Embeddings", typeof(IEmbeddingProvider).Namespace);
        Assert.Equal("SealVector.Models", typeof(VectorIndex).Assembly.GetName().Name);
        Assert.Equal("SealVector.Abstractions", typeof(IEmbeddingProvider).Assembly.GetName().Name);
    }
}
