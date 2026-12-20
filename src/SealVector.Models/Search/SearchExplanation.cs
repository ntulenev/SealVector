using System.Collections.Immutable;

namespace SealVector.Models.Search;

/// <summary>
/// Opt-in evidence from a single search, before any rounding for display.
/// </summary>
/// <param name="Query">
/// Coordinates used to score the candidates.
/// </param>
/// <param name="VectorMs">
/// Index traversal, filtering and raw scoring in milliseconds.
/// </param>
/// <param name="HybridMs">
/// Additional label reranking in milliseconds.
/// </param>
public sealed record SearchExplanation(ImmutableArray<float> Query, double VectorMs, double HybridMs);
