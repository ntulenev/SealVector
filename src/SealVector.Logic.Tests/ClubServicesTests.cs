using System.Collections.Immutable;

using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Logic.Tests;

[Trait("Category", "Unit")]
public sealed class ClubServicesTests : IVectorCatalog, IEmbeddingProvider, IEmbeddingDirectory
{
    [Fact]
    public async Task ApplicationServicesUseTheSelectedIndexAndPreserveOrderingAsync()
    {
        var collections = ServiceFactory.Collections(this);
        collections.Create(_clubs, _index.Spec);
        Assert.Equal(_clubs, Assert.Single(collections.List()).Name);
        var info = ServiceFactory.Info(this, this);
        Assert.Equal(["United"], info.Labels);
        Assert.True(info.Describe(_clubs).Replay);
        var import = ServiceFactory.Import(this, this);
        Assert.Equal(2, await import.ImportAsync(_clubs, [new(new("mun"), "United"),
            new(new("lee"), "Leeds"), new(new("ars"), "Arsenal", vector: [0, 1])], default));
        var records = ServiceFactory.Records(this);
        Assert.Equal("Leeds", records.Find(_clubs, new("lee"))!.Text);
        var analysis = ServiceFactory.Analysis(this);
        Assert.Equal(3, analysis.Project(_clubs).Length);
        var projected = analysis.ProjectQuery(_clubs, [1, 0]);
        Assert.Equal("query", projected.Query.Id);
        Assert.Equal(3, projected.Points.Length);
        Assert.NotEmpty(analysis.Compare(_clubs));
        var search = ServiceFactory.Search(this, this);
        var result = await search.SearchAsync(_clubs,
            new("United", null, 1) { Hybrid = true, Explain = true }, default);
        Assert.Equal("mun", Assert.Single(result.Hits).Id);
        Assert.NotNull(result.Explanation);
        Assert.True(records.Delete(_clubs, new("mun")));
        Assert.Equal(2, records.List(_clubs).Length);
        Assert.True(collections.Drop(_clubs));
    }

    [Fact]
    public async Task AnalysisAndHybridRejectInvalidInputsBeforeCallingTheProviderAsync()
    {
        var analysis = ServiceFactory.Analysis(this);
        Assert.Throws<ArgumentException>(() => analysis.Project(_clubs));
        var search = ServiceFactory.Search(this, this);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            search.SearchAsync(_clubs, new(null, [1, 0], 1) { Hybrid = true }, default));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            search.SearchAsync(_clubs, new("United", null, 101) { Hybrid = true }, default));
        Assert.Equal(0, _calls);
        _index.UpsertBatch(Enumerable.Range(0, 2001).Select(i => new VectorRecord($"club-{i}", "Team", [1, 0])));
        Assert.Throws<ArgumentException>(() => analysis.Compare(_clubs));
    }

    VectorIndex IIndexLookup.Open(CollectionName name)
    {
        Assert.Equal(_clubs, name);
        return _index;
    }

    ImmutableArray<CollectionSummary> IVectorCatalog.List() => [new(_clubs, _index.Spec, _index.Count)];

    VectorIndex IVectorCatalog.Create(CollectionName name, CollectionSpec spec) => _index;

    bool IVectorCatalog.Drop(CollectionName name) => name == _clubs;

    IReadOnlyList<string> IEmbeddingDirectory.Labels => ["United"];

    EmbeddingAvailability IEmbeddingDirectory.Describe(VectorSpace space) => new(false, space == _index.Spec.Space);

    Task<EmbeddingBatch> IEmbeddingProvider.GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        _calls++;
        var vectors = texts.Select(t => t == "United" ? new float[] { 1, 0 } : new float[] { 1, 1 }).ToArray();
        return Task.FromResult(new EmbeddingBatch(vectors, texts.Count));
    }

    private int _calls;
    private readonly CollectionName _clubs = new("clubs");
    private readonly VectorIndex _index = new(new(new("football", 2)));
}
