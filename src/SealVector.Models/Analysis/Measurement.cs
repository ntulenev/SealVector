namespace SealVector.Models.Analysis;

/// <summary>
/// One local search benchmark.
/// </summary>
/// <param name="Variant">
/// Index and parameters.
/// </param>
/// <param name="Recall">
/// Fraction of exact neighbors recovered.
/// </param>
/// <param name="P50Us">
/// Median microseconds per query.
/// </param>
/// <param name="P95Us">
/// Tail microseconds per query.
/// </param>
/// <param name="PayloadBytes">
/// Vector payload including quantization scales.
/// </param>
/// <param name="BuildAllocated">
/// Cumulative managed bytes allocated during construction.
/// </param>
/// <param name="BuildMs">
/// Construction milliseconds.
/// </param>
/// <param name="Lists">
/// Inverted list sizes.
/// </param>
public sealed record Measurement(
    string Variant,
    double Recall,
    double P50Us,
    double P95Us,
    long PayloadBytes,
    long BuildAllocated,
    double BuildMs,
    int[] Lists);
