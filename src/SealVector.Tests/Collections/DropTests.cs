using Microsoft.Extensions.DependencyInjection;

using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Collections;

[Trait("Category", "Unit")]
public sealed class DropTests : IEmbeddingProvider
{
    [Fact]
    public async Task RecreatedCollectionCannotAcceptAnOldImportAsync()
    {
        using var host = TestHost.Build(this);
        var catalog = host.Services.GetRequiredService<IVectorCatalog>();
        var imports = host.Services.GetRequiredService<IImportService>();
        var name = new CollectionName("clubs");
        var old = catalog.Create(name, new(new("sports", 2)));
        old.UpsertVector(new("lee", "Leeds", [1, 0]));
        var pending = imports.ImportAsync(name, [new(new("mun"), "United")], default);
        Assert.False(pending.IsCompleted);
        Assert.True(catalog.Drop(name));
        var current = catalog.Create(name, old.Spec);
        _reply.SetResult(new([[0, 1]], 13));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pending);
        Assert.Throws<InvalidOperationException>(() => old.Delete(new("lee")));
        Assert.Equal("lee", Assert.Single(old.Snapshot()).Id);
        Assert.Empty(current.Snapshot());
        current.UpsertVector(new("new", "Newcastle", [0, 1]));
        Assert.Equal("new", Assert.Single(current.Snapshot()).Id);
    }

    Task<EmbeddingBatch> IEmbeddingProvider.GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token) => _reply.Task;

    private readonly TaskCompletionSource<EmbeddingBatch> _reply =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
