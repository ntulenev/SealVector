using System.Collections.Immutable;

using Microsoft.AspNetCore.Http.Features;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Routing.Tests;

internal sealed class LeagueServices : ICollectionService, IRecordService, IImportService, IInteractiveAnalysis,
    IEmbeddingInfoService, ISearchService, ITeamResolution, IHttpRequestBodyDetectionFeature
{
    public bool CanHaveBody => true;

    public bool CanReview => true;

    public IReadOnlyList<string> Labels => ["United"];

    public EmbeddingAvailability Describe(CollectionName name) => new(false, true);

    public void Create(CollectionName name, CollectionSpec spec) => Assert.Equal(_spec, spec);

    public ImmutableArray<CollectionSummary> List() => [new(new("teams"), _spec, 1)];

    public bool Drop(CollectionName name) => name.Value == "teams";

    public VectorRecord? Find(CollectionName name, RecordId id) => id == _team.Key ? _team : null;

    public ImmutableArray<VectorRecord> List(CollectionName name) => [_team];

    public bool Delete(CollectionName name, RecordId id) => id == _team.Key;

    public Task<int> ImportAsync(CollectionName name, IEnumerable<VectorInput> inputs, CancellationToken token)
    {
        Assert.Equal(_team.Key, Assert.Single(inputs).Id);
        return Task.FromResult(7);
    }

    public ImmutableArray<MapPoint> Project(CollectionName name) => [new("mun", 1, 0)];

    public QueryProjection ProjectQuery(CollectionName name, ImmutableArray<float> query) =>
        new(new("query", query[0], query[1]), Project(name));

    public ImmutableArray<Measurement> Compare(CollectionName name) => [new("Flat", 1, 1, 2, 8, 10, 0, [1])];

    public Task<SearchResult> SearchAsync(CollectionName name, VectorQuery query, CancellationToken token)
    {
        var hit = new Hit(_team.Id, _team.Text, _team.Metadata, 1);
        return Task.FromResult(new SearchResult([hit with { Hybrid = query.Hybrid ? new(1, 1, 1) : null }],
            TimeSpan.Zero, TimeSpan.Zero, 3)
        { Explanation = query.Explain ? new([1, 0], 1, 2) : null });
    }

    public Task<TeamResolution> ResolveAsync(TeamLabel source, bool review, CancellationToken token)
    {
        Assert.True(source.Squad.Complete);
        var hit = new Hit("mun", "United", source.Squad.Attributes(), 1);
        ReviewDecision? decision = review
            ? new(source.Text == "United" ? new("mun") : null, true, new(23, 1))
            : null;
        return Task.FromResult(new TeamResolution(review ? null : new("mun"), [new(hit, true, [])], decision, 1));
    }

    private readonly VectorRecord _team = new("mun", "United", [1, 0]);
    private readonly CollectionSpec _spec = new(new("league", 2));
}
