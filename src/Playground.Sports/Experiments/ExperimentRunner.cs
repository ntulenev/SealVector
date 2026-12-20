using Microsoft.Extensions.Options;

using Playground.Sports.Matching;
using Playground.Sports.Roster;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Resolution.Matching;

namespace Playground.Sports.Experiments;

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
    /// <param name="report">
    /// Presentation destination for measurements and matching decisions.
    /// </param>
    /// <param name="spaces">
    /// Vector spaces selected at host composition.
    /// </param>
    public ExperimentRunner(ISportsStore store, IEnumerable<IEmbeddingProvider> providers,
        IEnumerable<ITeamReviewer> reviewers, IExperimentReport report, IOptions<ExperimentSpaces> spaces)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(reviewers);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(spaces);
        _report = report;
        _spaces = spaces.Value;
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
            Evaluation.ShowIdentities(corpus, _report);
        }
        var labels = corpus.Labels();
        foreach (var space in _spaces.Select(plan.Compare))
        {
            token.ThrowIfCancellationRequested();
            var batch = live is not null
                ? await RefreshAsync(live, space, labels, [], token)
                : await _store.ReadAsync(space, labels, default, token);
            token.ThrowIfCancellationRequested();
            _report.Batch(space, batch.InputTokens, plan.Live);
            var vectors = labels.Zip(batch.Vectors).ToDictionary();
            var teams = corpus.Teams.Select(t =>
                new VectorRecord(t.Id.Value, t.Text, vectors[t.Text], t.Squad.Attributes())).ToArray();
            var queries = corpus.Queries.Select(q => vectors[q.Text]).ToArray();
            if (plan.Study)
            {
                Evaluation.Report(corpus.Queries, teams, queries, space, _report);
                if (space == _spaces.Primary)
                {
                    await StudyPrimaryAsync(corpus, teams, queries, extra, token);
                }
            }
            if (space == _spaces.Primary && _reviewer is not null)
            {
                await ReviewReport.RunAsync(_reviewer, corpus.Queries, teams, queries, _report, token,
                    plan.Hybrid);
            }
            token.ThrowIfCancellationRequested();
            Evaluation.ShowRankings(corpus.Queries, teams, queries, plan.Hybrid, _report);
        }
    }

    private async Task StudyPrimaryAsync(Corpus corpus, VectorRecord[] teams, float[][] queries,
        TranslationRefresh? refresh, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var space = _spaces.Primary;
        Study.Indexes(space, teams, queries, _report);
        token.ThrowIfCancellationRequested();
        Study.Synthetic(_report);
        token.ThrowIfCancellationRequested();
        var inputs = Study.ContextLabels(corpus);
        var extra = refresh is null
            ? await _store.ReadAsync(space, inputs, new TranslationCount(teams.Length), token)
            : await RefreshAsync(refresh.Provider, space, inputs, refresh.Translations, token);
        token.ThrowIfCancellationRequested();
        Study.Extras(corpus, teams, inputs.Length, extra, _report);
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
        await _store.SaveAsync(space, labels, batch, new TranslationCount(translations.Length), token);
        return batch;
    }

    private readonly IExperimentReport _report;
    private readonly ExperimentSpaces _spaces;
    private readonly ISportsStore _store;
    private readonly IEmbeddingProvider? _provider;
    private readonly ITeamReviewer? _reviewer;
}
