using System.Text.Json.Serialization;

namespace Playground.Routing.Transport;

/// <summary>
/// Results and usage returned to the browser and SDK.
/// </summary>
/// <param name="Hits">
/// Ranked records.
/// </param>
/// <param name="EmbeddingMs">
/// Time spent obtaining a vector.
/// </param>
/// <param name="SearchMs">
/// Total ranking time.
/// </param>
/// <param name="Tokens">
/// Billed embedding tokens.
/// </param>
/// <param name="Explanation">
/// Optional query details.
/// </param>
/// <param name="CacheHit">
/// Whether the host reused a cached live vector.
/// </param>
internal sealed record RankingResponse(
    IReadOnlyList<HitResponse> Hits,
    double EmbeddingMs,
    double SearchMs,
    int Tokens,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ExplanationResponse? Explanation,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CacheHit);
