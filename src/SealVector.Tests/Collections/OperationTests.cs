using Microsoft.Extensions.DependencyInjection;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Search;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Tests.Embeddings;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Collections;

[Trait("Category", "Unit")]
public sealed class OperationTests
{
    [Fact]
    public async Task TypedCatalogAndLegacyApiShareOneAggregateAsync()
    {
        using var host = TestHost.Build(ProviderFactory.Create(out var recorder));
        var embedded = host.Services.GetRequiredService<IVectorDatabase>();
        var catalog = host.Services.GetRequiredService<IVectorCatalog>();
        var name = new CollectionName("clubs");
        var index = catalog.Create(name, new(new("sports", 2)));
        var key = new RecordId("mun");
        var imports = host.Services.GetRequiredService<IImportService>();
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
        using var host = TestHost.Build(ProviderFactory.Create(out var recorder));
        var catalog = host.Services.GetRequiredService<IVectorCatalog>();
        var name = new CollectionName("clubs");
        var index = catalog.Create(name, new(new("sports", 2)));
        var filter = new Dictionary<string, string> { ["age"] = "Senior" };
        index.UpsertVector(new("mun", "Manchester United", [0, 1], filter));
        index.UpsertVector(new("mun-u19", "Manchester United U19", [1, 0]));
        float[] vector = [1, 0];
        var request = new VectorQuery(null, vector, 1, filter);
        filter.Clear();
        vector[0] = 0;
        var search = host.Services.GetRequiredService<ISearchService>();
        var response = await search.SearchAsync(name, request, default);
        Assert.Equal("mun", Assert.Single(response.Hits).Id);
        Assert.Null(recorder.Last);
        Assert.Throws<ArgumentException>(() => new VectorQuery("United", [1, 0], 1));
    }

    [Fact]
    public void AnalysisEnforcesInteractiveBoundsBeforeRanking()
    {
        using var host = TestHost.Build();
        var catalog = host.Services.GetRequiredService<IVectorCatalog>();
        var name = new CollectionName("players");
        var index = catalog.Create(name, new(new("sports", 2)));
        var analysis = host.Services.GetRequiredService<ICollectionAnalysis>();
        Assert.Throws<ArgumentException>(() => analysis.Project(name));
        index.UpsertBatch(Enumerable.Range(0, 2001).Select(i => new VectorRecord($"p{i}", "Player", [1, i])));
        Assert.Throws<ArgumentException>(() => analysis.Compare(name));
    }
}
