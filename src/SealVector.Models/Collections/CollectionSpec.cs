using SealVector.Models.Embeddings;
using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Fixed collection schema and index defaults.
/// </summary>
/// <param name="Space">
/// Model identity.
/// </param>
/// <param name="Metric">
/// Ranking function.
/// </param>
/// <param name="Index">
/// Candidate selection strategy.
/// </param>
/// <param name="Clusters">
/// IVF list count.
/// </param>
/// <param name="NProbe">
/// Nearest lists visited per search.
/// </param>
/// <param name="M">
/// Graph degree per upper layer.
/// </param>
/// <param name="EfConstruction">
/// Construction candidate width.
/// </param>
/// <param name="EfSearch">
/// Search candidate width.
/// </param>
public sealed record CollectionSpec(
    VectorSpace Space,
    DistanceMetric Metric = DistanceMetric.Cosine,
    IndexType Index = IndexType.Flat,
    int Clusters = 8,
    int NProbe = 2,
    int M = 12,
    int EfConstruction = 64,
    int EfSearch = 32)
{
    /// <summary>
    /// Rejects unsupported metrics, index types and invalid IVF or graph tuning values.
    /// </summary>
    internal (ProbeCount Probes, SearchWidth Width) Validate()
    {
        ArgumentNullException.ThrowIfNull(Space);
        if (!Enum.IsDefined(Metric) || !Enum.IsDefined(Index))
        {
            throw new ArgumentException("Unknown metric or index.");
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Clusters);
        var probes = new ProbeCount(NProbe);
        const int MAX_DEGREE = 512;
        if (M <= 1 || M > MAX_DEGREE || EfConstruction < M || EfSearch <= 0)
        {
            throw new ArgumentException("Expected 2 to 512 links, construction width at least M and positive search.");
        }
        return (probes, new SearchWidth(EfSearch));
    }
}
