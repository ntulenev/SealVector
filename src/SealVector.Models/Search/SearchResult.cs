using System.Collections.Immutable;

using SealVector.Models.Embeddings;

namespace SealVector.Models.Search;

/// <summary>
/// Ranked hits and the measured cost of one query.
/// </summary>
/// <param name="Hits">
/// Immutable ranked matches.
/// </param>
/// <param name="Embedding">
/// Time resolving text.
/// </param>
/// <param name="Search">
/// Local search time.
/// </param>
/// <param name="Tokens">
/// Provider input tokens.
/// </param>
public sealed record SearchResult(ImmutableArray<Hit> Hits, TimeSpan Embedding, TimeSpan Search,
    int Tokens)
{
    /// <summary>
    /// Gets the opt-in query coordinates and timing breakdown.
    /// </summary>
    public SearchExplanation? Explanation { get; init; }

    /// <summary>
    /// Gets whether the live query vector was served from memory.
    /// </summary>
    public bool CacheHit { get; init; }

    /// <summary>
    /// Identifies the provider or stored representation that supplied the vector.
    /// </summary>
    public EmbeddingSource Source { get; init; }
}
