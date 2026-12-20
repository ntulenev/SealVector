using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Embeddings;

namespace Playground.Abstractions.Experiments;

/// <summary>
/// Scores deterministic identity decisions and retrieval accuracy.
/// </summary>
internal interface IExperimentEvaluation
{
    /// <summary>
    /// Checks player and championship identities.
    /// </summary>
    /// <param name="corpus">
    /// Canonical sports roster.
    /// </param>
    void ShowIdentities(Corpus corpus);

    /// <summary>
    /// Reports candidate ranks and squad conflicts.
    /// </summary>
    /// <param name="sample">
    /// Candidates and labeled query vectors in matching order.
    /// </param>
    /// <param name="hybrid">
    /// Whether to combine text and vector scores.
    /// </param>
    void ShowRankings(ExperimentSample sample, bool hybrid);

    /// <summary>
    /// Compares distance metrics, reranking and deterministic decisions.
    /// </summary>
    /// <param name="sample">
    /// Candidates and labeled query vectors in matching order.
    /// </param>
    /// <param name="space">
    /// Embedding model and width used to build the sample.
    /// </param>
    void Report(ExperimentSample sample, VectorSpace space);
}
