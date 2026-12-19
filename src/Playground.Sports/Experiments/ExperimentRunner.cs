using SealVector;

namespace Sports;

/// <summary>
/// Executes one sports experiment without resolving services inside the workflow.
/// </summary>
internal sealed class ExperimentRunner : IExperimentRunner
{
    /// <summary>
    /// Accepts the capabilities enabled by the composition root.
    /// </summary>
    /// <param name="store">
    /// Corpus and replay storage.
    /// </param>
    /// <param name="providers">
    /// One live vectorizer when a batch is refreshed.
    /// </param>
    /// <param name="reviewers">
    /// One reviewer when chat review is enabled.
    /// </param>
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
        if ((!plan.RequiresEmbeddings && _provider is not null) || plan.Review != (_reviewer is not null))
        {
            throw new InvalidOperationException("The selected experiment must match the configured host.");
        }
        var live = plan.Live ? RequireProvider() : null;
        var refresh = plan.Refresh ? RequireProvider() : null;
        token.ThrowIfCancellationRequested();
        var corpus = await _store.LoadCorpusAsync(token);
        var extra = plan.Study && refresh is not null
            ? new TranslationRefresh(refresh, await LoadTranslationsAsync(corpus.Teams.Length, token))
            : null;
        if (plan.Hybrid)
        {
            Evaluation.ShowIdentities(corpus);
        }
        var labels = corpus.Labels();
        foreach (var space in plan.Spaces())
        {
            token.ThrowIfCancellationRequested();
            var batch = live is not null
                ? await RefreshAsync(live, space, labels, [], token)
                : await _store.ReadAsync(space, labels, 0, token);
            token.ThrowIfCancellationRequested();
            Console.WriteLine($"{space.Model} / {space.Dimensions}D / {batch.InputTokens} source tokens " +
                $"/ live={plan.Live}");
            var vectors = labels.Zip(batch.Vectors).ToDictionary();
            var teams = corpus.Teams.Select(t =>
                new VectorRecord(t.Id.Value, t.Text, vectors[t.Text], t.Squad.Attributes())).ToArray();
            var queries = corpus.Queries.Select(q => vectors[q.Text]).ToArray();
            if (plan.Study)
            {
                Evaluation.Report(corpus.Queries, teams, queries, space);
                if (space == ExperimentPlan.Primary)
                {
                    await StudyPrimaryAsync(corpus, teams, queries, extra, token);
                }
            }
            if (space == ExperimentPlan.Primary && _reviewer is not null)
            {
                await ReviewReport.RunAsync(_reviewer, corpus.Queries, teams, queries, Console.Out, token,
                    plan.Hybrid);
            }
            token.ThrowIfCancellationRequested();
            Evaluation.ShowRankings(corpus.Queries, teams, queries, plan.Hybrid);
        }
    }

    private async Task StudyPrimaryAsync(Corpus corpus, VectorRecord[] teams, float[][] queries,
        TranslationRefresh? refresh, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var space = ExperimentPlan.Primary;
        Study.Indexes(space, teams, queries);
        token.ThrowIfCancellationRequested();
        Study.Synthetic();
        token.ThrowIfCancellationRequested();
        var inputs = Study.ContextLabels(corpus);
        var extra = refresh is null
            ? await _store.ReadAsync(space, inputs, teams.Length, token)
            : await RefreshAsync(refresh.Provider, space, inputs, refresh.Translations, token);
        token.ThrowIfCancellationRequested();
        Study.Extras(corpus, teams, inputs.Length, extra);
    }

    private async Task<string[]> LoadTranslationsAsync(int teamCount, CancellationToken token)
    {
        var translations = await _store.LoadTranslationsAsync(token);
        if (translations.Length != teamCount || translations.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException("One nonblank translated name per team is required.");
        }
        return translations;
    }

    private IEmbeddingProvider RequireProvider() =>
        _provider ?? throw new InvalidOperationException("Live embeddings are disabled.");

    private async Task<EmbeddingBatch> RefreshAsync(IEmbeddingProvider provider, VectorSpace space,
        string[] labels, string[] translations, CancellationToken token)
    {
        var batch = await provider.GenerateBatchAsync(space, [.. labels, .. translations], token);
        token.ThrowIfCancellationRequested();
        await _store.SaveAsync(new Replay(space, labels, batch), translations.Length, token);
        return batch;
    }

    private readonly ISportsStore _store;
    private readonly IEmbeddingProvider? _provider;
    private readonly ITeamReviewer? _reviewer;
}
