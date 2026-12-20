using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace Playground.Models.Matching;

/// <summary>
/// Keeps the ranked teams and labeled queries aligned for one experiment batch.
/// </summary>
internal sealed class ExperimentSample
{
    /// <summary>
    /// Snapshots provider buffers so later requests cannot change a measured ranking.
    /// </summary>
    /// <param name="cases">
    /// Labeled examples in query order.
    /// </param>
    /// <param name="teams">
    /// Candidates available for ranking.
    /// </param>
    /// <param name="queries">
    /// One query vector per example.
    /// </param>
    internal ExperimentSample(IEnumerable<Example> cases, IEnumerable<VectorRecord> teams,
        IEnumerable<float[]> queries)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(teams);
        ArgumentNullException.ThrowIfNull(queries);
        Cases = [.. cases];
        Teams = [.. teams];
        Queries = [.. queries.Select(vector => vector.ToImmutableArray())];
        if (Teams.IsEmpty || Cases.IsEmpty || Queries.Length != Cases.Length)
        {
            throw new ArgumentException("Expected candidates and one vector for each labeled query.");
        }
    }

    /// <summary>
    /// Gets the examples in query order.
    /// </summary>
    internal ImmutableArray<Example> Cases { get; }

    /// <summary>
    /// Gets the candidate teams in corpus order.
    /// </summary>
    internal ImmutableArray<VectorRecord> Teams { get; }

    /// <summary>
    /// Gets the vector corresponding to each example.
    /// </summary>
    internal ImmutableArray<ImmutableArray<float>> Queries { get; }
}
