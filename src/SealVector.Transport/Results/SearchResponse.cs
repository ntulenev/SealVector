using System.Text.Json.Serialization;

using SealVector.Models.Embeddings;
using SealVector.Models.Search;

namespace SealVector.Transport.Results;

/// <summary>
/// Ranked hits and separate timing measurements.
/// </summary>
/// <param name="Hits">
/// Best first.
/// </param>
/// <param name="EmbeddingMs">
/// Time spent resolving text.
/// </param>
/// <param name="SearchMs">
/// Local engine time.
/// </param>
/// <param name="Tokens">
/// Input tokens billed.
/// </param>
public sealed record SearchResponse(
    Hit[] Hits,
    double EmbeddingMs,
    double SearchMs,
    int Tokens)
{
    /// <summary>
    /// Gets the query vector and local timings when requested.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SearchExplanation? Explanation { get; init; }

    /// <summary>
    /// Gets whether the live query vector was served from memory.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CacheHit { get; init; }

    /// <summary>
    /// Identifies the provider or stored representation that supplied the vector.
    /// </summary>
    public EmbeddingSource Source { get; init; }
}
