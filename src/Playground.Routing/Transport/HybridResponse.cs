namespace Playground.Routing.Transport;

/// <summary>
/// Ranking components for a hybrid hit.
/// </summary>
/// <param name="Vector">
/// Normalized vector similarity.
/// </param>
/// <param name="Lexical">
/// Normalized label similarity.
/// </param>
/// <param name="Combined">
/// Score used to order the candidates.
/// </param>
internal sealed record HybridResponse(
    double Vector,
    double Lexical,
    double Combined);
