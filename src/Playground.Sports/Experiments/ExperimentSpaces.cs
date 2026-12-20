using System.Collections.Immutable;

using SealVector.Models.Embeddings;

namespace Playground.Sports.Experiments;

/// <summary>
/// Defines the vector spaces available to the sports experiment.
/// </summary>
/// <param name="Primary">
/// Space for team resolution and the contextual study.
/// </param>
/// <param name="Alternatives">
/// Additional spaces in comparison order.
/// </param>
internal sealed record ExperimentSpaces(VectorSpace Primary, ImmutableArray<VectorSpace> Alternatives)
{
    /// <summary>
    /// Enumerates the primary space before any requested comparisons.
    /// </summary>
    /// <param name="compare">
    /// Whether to include the alternative spaces.
    /// </param>
    internal IEnumerable<VectorSpace> Select(bool compare) =>
        compare ? Alternatives.Prepend(Primary) : [Primary];
}
