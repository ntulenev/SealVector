namespace SealVector.Models.Search;

/// <summary>
/// Explains the ranking of a text candidate independently of its raw vector score.
/// </summary>
/// <param name="Vector">
/// Metric value mapped to the unit interval.
/// </param>
/// <param name="Lexical">
/// Normalized label similarity.
/// </param>
/// <param name="Combined">
/// Mean of the two signals.
/// </param>
public sealed record HybridEvidence(double Vector, double Lexical, double Combined);
