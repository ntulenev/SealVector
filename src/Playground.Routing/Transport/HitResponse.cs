using System.Text.Json.Serialization;

namespace Playground.Routing.Transport;

/// <summary>
/// A ranked record in a search or team shortlist.
/// </summary>
/// <param name="Id">
/// Record identifier.
/// </param>
/// <param name="Text">
/// Stored label.
/// </param>
/// <param name="Metadata">
/// Stored attributes.
/// </param>
/// <param name="Score">
/// Original metric value.
/// </param>
/// <param name="Hybrid">
/// Optional hybrid score details.
/// </param>
internal sealed record HitResponse(
    string Id,
    string Text,
    IReadOnlyDictionary<string, string> Metadata,
    double Score,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HybridResponse? Hybrid);
