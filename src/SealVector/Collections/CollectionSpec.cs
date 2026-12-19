namespace SealVector;

/// <summary>Fixed collection schema and index defaults.</summary>
/// <param name="Space">Model identity.</param>
/// <param name="Metric">Ranking function.</param>
/// <param name="Index">Candidate selection strategy.</param>
/// <param name="Clusters">IVF list count.</param>
/// <param name="NProbe">Nearest lists visited per search.</param>
public sealed record CollectionSpec(
    VectorSpace Space,
    DistanceMetric Metric = DistanceMetric.Cosine,
    IndexType Index = IndexType.Flat,
    int Clusters = 8,
    int NProbe = 2)
{
    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Space);
        if (!Enum.IsDefined(Metric) || !Enum.IsDefined(Index))
        {
            throw new ArgumentException("Unknown metric or index.");
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Clusters);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(NProbe);
    }
}
