using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace Playground.Logic.Experiments;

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
    /// <param name="evaluation">
    /// Scores retrieval and identity decisions.
    /// </param>
    /// <param name="study">
    /// Measures index and translation performance.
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
        IExperimentEvaluation evaluation, IExperimentStudy study, IEnumerable<IReviewEvaluation> reviewers,
        IExperimentReport report, IOptions<ExperimentSpaces> spaces)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(evaluation);
        ArgumentNullException.ThrowIfNull(study);
        ArgumentNullException.ThrowIfNull(reviewers);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(spaces);
        _evaluation = evaluation;
        _study = study;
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
            ? new TeamTranslations(corpus.Teams.Length, await _store.LoadTranslationsAsync(token))
            : null;
        if (plan.Hybrid)
        {
            _evaluation.ShowIdentities(corpus);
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
            var sample = new ExperimentSample(corpus.Queries, teams, corpus.Queries.Select(q => vectors[q.Text]));
            if (plan.Study)
            {
                _evaluation.Report(sample, space);
                if (space == _spaces.Primary)
                {
                    await StudyPrimaryAsync(corpus, sample, extra, token);
                }
            }
            if (space == _spaces.Primary && _reviewer is not null)
            {
                await _reviewer.RunAsync(sample, plan.Hybrid, token);
            }
            token.ThrowIfCancellationRequested();
            _evaluation.ShowRankings(sample, plan.Hybrid);
        }
    }

    private async Task StudyPrimaryAsync(Corpus corpus, ExperimentSample sample,
        TeamTranslations? translations, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var space = _spaces.Primary;
        _study.Measure(sample, space, token);
        token.ThrowIfCancellationRequested();
        var inputs = corpus.ContextLabels();
        var extra = translations is null
            ? await _store.ReadAsync(space, inputs, new TranslationCount(sample.Teams.Length), token)
            : await RefreshAsync(RequireProvider(), space, inputs, translations.Names, token);
        token.ThrowIfCancellationRequested();
        _study.Extras(sample, corpus, inputs.Length, extra);
    }

    private IEmbeddingProvider RequireProvider() =>
        _provider ?? throw new InvalidOperationException("Live embeddings are disabled.");

    private async Task<EmbeddingBatch> RefreshAsync(IEmbeddingProvider provider, VectorSpace space,
        string[] labels, IReadOnlyList<string> translations, CancellationToken token)
    {
        var batch = await provider.GenerateBatchAsync(space, [.. labels, .. translations], token);
        token.ThrowIfCancellationRequested();
        await _store.SaveAsync(space, labels, batch, new TranslationCount(translations.Count), token);
        return batch;
    }

    private readonly IExperimentReport _report;
    private readonly ExperimentSpaces _spaces;
    private readonly ISportsStore _store;
    private readonly IEmbeddingProvider? _provider;
    private readonly IExperimentEvaluation _evaluation;
    private readonly IExperimentStudy _study;
    private readonly IReviewEvaluation? _reviewer;
}
