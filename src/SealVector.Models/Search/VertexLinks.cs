using System.Collections.Immutable;

namespace SealVector.Models.Search;

/// <summary>
/// Adjacency for one vertex in a compacted graph.
/// </summary>
/// <param name="Layers">
/// Neighbor positions from the base layer upwards.
/// </param>
internal sealed record VertexLinks(ImmutableArray<ImmutableArray<int>> Layers);
