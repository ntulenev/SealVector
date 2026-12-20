using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Competitions;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Matching;

namespace Playground.Sports.Tests;

internal sealed class LeagueStore : ISportsStore, IEmbeddingProvider, ITeamReviewer
{
    public Task<Corpus> LoadCorpusAsync(CancellationToken token)
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var united = new Team(new("mun"), "Manchester United", squad);
        var teams = new[] { united, new Team(new("lee"), "Leeds United", squad) };
        Player player = new(new("alex"), "Alex", united.Id, new("Forward"));
        Championship cup = new(new("fa"), "FA Cup", new("Football"), new("Cup"));
        Example[] queries =
        [
            new(new("Man Utd", squad), united.Id),
            new(new("Town", squad with { Age = null }), null),
            new(new("Leeds U", squad), new("lee"))
        ];
        return Task.FromResult(new Corpus(teams, [cup], [player], queries));
    }

    public Task<string[]> LoadTranslationsAsync(CancellationToken token) => Task.FromResult(Translations);

    public Task<EmbeddingBatch> ReadAsync(VectorSpace space, IReadOnlyList<string> labels,
        TranslationCount translations, CancellationToken token)
    {
        Reads++;
        return Task.FromResult(Batch(translations.TotalFor(labels)));
    }

    public Task SaveAsync(VectorSpace space, IReadOnlyList<string> labels, EmbeddingBatch batch,
        TranslationCount translations, CancellationToken token)
    {
        batch.Validate(space, translations.TotalFor(labels));
        Writes.Add(translations.Value);
        return Task.CompletedTask;
    }

    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token) => Task.FromResult(Batch(texts.Count));

    public Task<ReviewAnswer> ReviewAsync(TeamLabel source, IReadOnlyList<Hit> candidates,
        CancellationToken token) => Task.FromResult(new ReviewAnswer(null, new(7, 1)));

    private static EmbeddingBatch Batch(int count) =>
        new(Enumerable.Range(0, count).Select(i => new float[] { 1, i }).ToArray(), count);

    internal List<int> Writes { get; } = [];

    internal int Reads { get; private set; }

    internal string[] Translations { get; init; } = ["Manchester", "Leeds"];
}
