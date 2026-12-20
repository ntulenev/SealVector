namespace SealVector.Benchmarks;

/// <summary>
/// A graph replay or a deterministic synthetic workload.
/// </summary>
/// <param name="Name">
/// Dataset name used in the report.
/// </param>
/// <param name="Count">
/// Synthetic player count, or zero to replay captured teams.
/// </param>
/// <param name="Width">
/// Number of synthetic features.
/// </param>
/// <param name="FullSweep">
/// Whether to export vectors and try every graph build setting.
/// </param>
internal sealed record GraphWorkload(
    string Name,
    int Count,
    int Width,
    bool FullSweep);
