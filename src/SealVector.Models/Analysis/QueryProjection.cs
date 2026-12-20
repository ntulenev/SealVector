using System.Collections.Immutable;

namespace SealVector.Models.Analysis;

/// <summary>
/// A query and its catalog neighbors in a common projection.
/// </summary>
/// <param name="Query">
/// Projected query location.
/// </param>
/// <param name="Points">
/// Projected records from the original snapshot.
/// </param>
public sealed record QueryProjection(
    MapPoint Query,
    ImmutableArray<MapPoint> Points);
