using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Embeddings;

namespace Playground.Abstractions.Experiments;

/// <summary>
/// Measures index performance and cross-language retrieval.
/// </summary>
internal interface IExperimentStudy
{
    /// <summary>
    /// Compares measured and synthetic indexes.
    /// </summary>
    /// <param name="sample">
    /// Candidates and labeled query vectors in matching order.
    /// </param>
    /// <param name="space">
    /// Embedding model and width used to build the sample.
    /// </param>
    /// <param name="token">
    /// Cancellation token for the experiment.
    /// </param>
    void Measure(ExperimentSample sample, VectorSpace space, CancellationToken token);

    /// <summary>
    /// Compares contextual and translated labels.
    /// </summary>
    /// <param name="sample">
    /// Candidates and labeled query vectors in matching order.
    /// </param>
    /// <param name="corpus">
    /// Canonical sports roster.
    /// </param>
    /// <param name="inputCount">
    /// Number of contextual labels preceding translated names.
    /// </param>
    /// <param name="batch">
    /// Combined contextual and translation vectors.
    /// </param>
    void Extras(ExperimentSample sample, Corpus corpus, int inputCount, EmbeddingBatch batch);
}
