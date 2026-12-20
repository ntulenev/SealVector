using System.Collections.Immutable;

namespace SealVector.Models.Search;

/// <summary>
/// A ranked document without its dense vector.
/// </summary>
/// <param name="Id">
/// Stored identifier.
/// </param>
/// <param name="Text">
/// Original label.
/// </param>
/// <param name="Metadata">
/// Document attributes.
/// </param>
/// <param name="Score">
/// Raw similarity or distance.
/// </param>
public sealed record Hit(string Id, string Text, ImmutableDictionary<string, string> Metadata, double Score)
{
    /// <summary>
    /// Gets the ranking signals when hybrid search was requested.
    /// </summary>
    public HybridEvidence? Hybrid { get; init; }
}
