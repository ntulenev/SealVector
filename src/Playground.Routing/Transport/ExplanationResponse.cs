namespace Playground.Routing.Transport;

/// <summary>
/// Query coordinates and timing details for the score inspector.
/// </summary>
/// <param name="Query">
/// Vector supplied to the index.
/// </param>
/// <param name="VectorMs">
/// Time spent on vector ranking.
/// </param>
/// <param name="HybridMs">
/// Time spent combining signals.
/// </param>
internal sealed record ExplanationResponse(
    IReadOnlyList<float> Query,
    double VectorMs,
    double HybridMs);
