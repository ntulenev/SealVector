using System.Text.Json.Serialization;

using SealVector.Models.Search;

namespace SealVector.Transport.Wire;

/// <summary>
/// Search by exactly one of text or vector.
/// </summary>
/// <param name="Text">
/// Label to embed.
/// </param>
/// <param name="Vector">
/// Raw query coordinates.
/// </param>
/// <param name="TopK">
/// Maximum hits.
/// </param>
/// <param name="Filter">
/// Required attributes.
/// </param>
/// <param name="Probes">
/// IVF partitions to probe.
/// </param>
/// <param name="EfSearch">
/// Graph search width.
/// </param>
public sealed record SearchRequest(
    string? Text = null,
    float[]? Vector = null,
    int TopK = 5,
    IReadOnlyDictionary<string, string>? Filter = null,
    int? Probes = null,
    int? EfSearch = null)
{
    /// <summary>
    /// Returns the query coordinates and local timing breakdown.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Explain { get; init; }

    /// <summary>
    /// Enables lexical reranking of the filtered text shortlist.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hybrid { get; init; }
}
