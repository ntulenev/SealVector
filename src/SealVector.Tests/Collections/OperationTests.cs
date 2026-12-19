namespace SealVector.Tests;

public sealed class OperationTests
{
    [Fact]
    public async Task TypedCatalogAndLegacyApiShareOneAggregateAsync()
    {
        IVectorDatabase embedded = new VectorDatabase();
        IVectorCatalog catalog = (IVectorCatalog)embedded;
        var name = new CollectionName("clubs");
        var index = catalog.Create(name, new(new("sports", 2)));
        var key = new RecordId("mun");
        var provider = ProviderFactory.Create(out var recorder);
        IImportService imports = new ImportService(catalog, provider);
        await imports.ImportAsync(name, [new(key, "Manchester United", vector: [1, 0])], default);
        var saved = catalog.List();
        Assert.Same(index.Get(key), embedded.Open(name.Value).Get(key.Value));
        Assert.True(index.Delete(key));
        Assert.Equal(0, embedded.Open(name.Value).Count);
        Assert.Equal(1, Assert.Single(saved).Count);
        Assert.True(embedded.Drop(name.Value));
        Assert.Empty(catalog.List());
        Assert.Null(recorder.Last);
    }

    [Fact]
    public async Task VectorQueriesFreezeInputsAndSkipTheProviderAsync()
    {
        IVectorCatalog catalog = new VectorDatabase();
        var name = new CollectionName("clubs");
        var index = catalog.Create(name, new(new("sports", 2)));
        var filter = new Dictionary<string, string> { ["age"] = "Senior" };
        index.UpsertVector(new("mun", "Manchester United", [0, 1], filter));
        index.UpsertVector(new("mun-u19", "Manchester United U19", [1, 0]));
        float[] vector = [1, 0];
        var request = new VectorQuery(null, vector, 1, filter);
        filter.Clear();
        vector[0] = 0;
        var provider = ProviderFactory.Create(out var recorder);
        ISearchService search = new SearchService(catalog, provider);
        var response = await search.SearchAsync(name, request, default);
        Assert.Equal("mun", Assert.Single(response.Hits).Id);
        Assert.Null(recorder.Last);
        Assert.Throws<ArgumentException>(() => new VectorQuery("United", [1, 0], 1));
    }

    [Fact]
    public void AnalysisEnforcesInteractiveBoundsBeforeRanking()
    {
        IVectorCatalog catalog = new VectorDatabase();
        var name = new CollectionName("players");
        var index = catalog.Create(name, new(new("sports", 2)));
        ICollectionAnalysis analysis = new CollectionAnalysis(catalog);
        Assert.Throws<ArgumentException>(() => analysis.Project(name));
        index.UpsertBatch(Enumerable.Range(0, 2001).Select(i => new VectorRecord($"p{i}", "Player", [1, i])));
        Assert.Throws<ArgumentException>(() => analysis.Compare(name));
    }
}
