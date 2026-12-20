using System.Collections.Immutable;

namespace SealVector.Models.Search;

/// <summary>
/// One centroid and its members in snapshot order.
/// </summary>
/// <param name="Center">
/// Trained cluster coordinates.
/// </param>
/// <param name="Positions">
/// Indices in the original row set.
/// </param>
internal sealed record InvertedList(ImmutableArray<float> Center, ImmutableArray<int> Positions);
