namespace Playground.Routing.Transport;

/// <summary>
/// One row in the benchmark comparison.
/// </summary>
/// <param name="Variant">
/// Index configuration.
/// </param>
/// <param name="Recall">
/// Fraction of exact neighbors returned.
/// </param>
/// <param name="P50Us">
/// Median latency in microseconds.
/// </param>
/// <param name="P95Us">
/// 95th percentile latency in microseconds.
/// </param>
/// <param name="PayloadBytes">
/// Bytes occupied by the vectors.
/// </param>
/// <param name="BuildAllocated">
/// Bytes allocated during construction.
/// </param>
/// <param name="BuildMs">
/// Elapsed build time in milliseconds.
/// </param>
/// <param name="Lists">
/// Populations of the inverted lists.
/// </param>
internal sealed record MeasurementResponse(
    string Variant,
    double Recall,
    double P50Us,
    double P95Us,
    long PayloadBytes,
    long BuildAllocated,
    double BuildMs,
    IReadOnlyList<int> Lists);
