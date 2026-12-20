using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace SealVector.Transport;

/// <summary>
/// Converts between collection settings in the HTTP contract and the embedded engine.
/// </summary>
internal static class CollectionMapping
{
    /// <summary>
    /// Copies all tuning values into the HTTP representation.
    /// </summary>
    /// <param name="spec">
    /// Settings supplied by the catalog or SDK caller.
    /// </param>
    internal static CollectionDto ToWire(CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(spec.Space);
        var space = new SpaceDto(spec.Space.Model, spec.Space.Dimensions);
        return new CollectionDto(space, (int)spec.Metric, (int)spec.Index, spec.Clusters, spec.NProbe,
            spec.M, spec.EfConstruction, spec.EfSearch);
    }

    /// <summary>
    /// Restores typed settings from a creation request or catalog response.
    /// </summary>
    /// <param name="payload">
    /// Collection settings received over HTTP.
    /// </param>
    internal static CollectionSpec ToSpec(CollectionDto payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(payload.Space);
        var space = new VectorSpace(payload.Space.Model, payload.Space.Dimensions);
        return new CollectionSpec(space, (DistanceMetric)payload.Metric, (IndexType)payload.Index,
            payload.Clusters, payload.NProbe, payload.M, payload.EfConstruction, payload.EfSearch);
    }
}
