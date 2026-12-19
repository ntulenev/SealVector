using SealVector;
using SealVector.Embeddings;

namespace Sports;

/// <summary>Executes one sports experiment without resolving services inside the workflow.</summary>
internal sealed class ExperimentRunner : IExperimentRunner
{
    /// <summary>Accepts the capabilities enabled by the composition root.</summary>
    /// <param name="store">Corpus and replay storage.</param>
    /// <param name="providers">One live vectorizer when a batch is refreshed.</param>
    /// <param name="reviewers">One reviewer when chat review is enabled.</param>
    public ExperimentRunner(ISportsStore store, IEnumerable<IEmbeddingProvider> providers,
        IEnumerable<ITeamReviewer> reviewers)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(reviewers);
        _store = store;
        _provider = providers.SingleOrDefault();
        _reviewer = reviewers.SingleOrDefault();
    }

    /// <inheritdoc/>
    public async Task RunAsync(ExperimentPlan plan, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.RequiresEmbeddings != (_provider is not null) || plan.Review != (_reviewer is not null))
        {
            throw new InvalidOperationException("The selected experiment must match the configured host.");
        }
        var corpus = await _store.LoadCorpusAsync(token);
        var labels = corpus.Labels();
        VectorSpace[] spaces = [new(OpenAiOptions.SMALL, COMPACT), new(OpenAiOptions.SMALL, MEDIUM),
            new(OpenAiOptions.SMALL, OpenAiOptions.SMALL_WIDTH), new(OpenAiOptions.LARGE, COMPACT)];
        foreach (var space in spaces.Take(plan.Compare ? spaces.Length : 1))
        {
            token.ThrowIfCancellationRequested();
            var batch = await ResolveAsync(space, labels, 0, plan.Live, token);
            Console.WriteLine($"{space.Model} / {space.Dimensions}D / {batch.InputTokens} source tokens " +
                $"/ live={plan.Live}");
            var vectors = labels.Zip(batch.Vectors).ToDictionary();
            var teams = corpus.Teams.Select(t =>
                new VectorRecord(t.Id.Value, t.Text, vectors[t.Text], t.Squad.Attributes())).ToArray();
            var queries = corpus.Queries.Select(q => vectors[q.Text]).ToArray();
            if (plan.Study)
            {
                Evaluation.Report(corpus.Queries, teams, queries, space);
                if (space == spaces[0])
                {
                    Study.Indexes(space, teams, queries);
                    Study.Synthetic();
                    var inputs = Study.ContextLabels(corpus);
                    var extra = await ResolveAsync(space, inputs, teams.Length, plan.Refresh, token);
                    Study.Extras(corpus, teams, inputs.Length, extra);
                }
            }
            if (space == spaces[0] && _reviewer is not null)
            {
                await Review.RunAsync(_reviewer, corpus.Queries, teams, queries, token);
            }
            foreach (var query in corpus.Queries)
            {
                var hits = FlatIndex.Search(teams, vectors[query.Text], TOP);
                var rank = Array.FindIndex(hits, h => h.Id == query.Expected?.Value) + 1;
                Console.WriteLine($"{query.Text,-25} expected={query.Expected?.Value,-7} rank={rank} " +
                    $"nearest={hits[0].Text}");
                if (query == corpus.Queries[0])
                {
                    var confirmed = IdentityRules.Confirm(query.Source, hits);
                    foreach (var h in hits)
                    {
                        var conflicts = query.Source.Squad.Attributes().Except(h.Metadata).Select(p => p.Key);
                        var reason = h.Id == confirmed?.Value ? "confirmed alias"
                            : string.Join(", ", conflicts.DefaultIfEmpty("review"));
                        Console.WriteLine($"  {h.Score:F5}  {h.Text,-30}  {reason}");
                    }
                }
            }
        }
    }

    private async Task<EmbeddingBatch> ResolveAsync(VectorSpace space, string[] labels, int translations,
        bool refresh, CancellationToken token)
    {
        if (!refresh)
        {
            return await _store.ReadAsync(space, labels, translations, token);
        }
        var translated = translations == 0 ? [] : await _store.LoadTranslationsAsync(token);
        if (translated.Length != translations)
        {
            throw new InvalidDataException("One translated name per team is required.");
        }
        var provider = _provider ?? throw new InvalidOperationException("Live embeddings are disabled.");
        var batch = await provider.GenerateBatchAsync(space, [.. labels, .. translated], token);
        await _store.SaveAsync(new Replay(space, labels, batch), translations, token);
        return batch;
    }

    private const int COMPACT = 256;
    private const int MEDIUM = 512;
    private const int TOP = 5;
    private readonly ISportsStore _store;
    private readonly IEmbeddingProvider? _provider;
    private readonly ITeamReviewer? _reviewer;
}
