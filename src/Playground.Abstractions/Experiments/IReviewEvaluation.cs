using Playground.Models.Matching;

namespace Playground.Abstractions.Experiments;

/// <summary>
/// Evaluates the optional review strategy for unresolved team labels.
/// </summary>
internal interface IReviewEvaluation
{
    /// <summary>
    /// Reports review outcomes and token usage.
    /// </summary>
    /// <param name="sample">
    /// Candidates and labeled query vectors in matching order.
    /// </param>
    /// <param name="hybrid">
    /// Whether to combine text and vector scores.
    /// </param>
    /// <param name="token">
    /// Cancellation token for the experiment.
    /// </param>
    Task RunAsync(ExperimentSample sample, bool hybrid, CancellationToken token);
}
