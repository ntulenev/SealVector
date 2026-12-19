namespace Playground.Routing.Transport;

/// <summary>
/// The temporary query and the records that share its axes.
/// </summary>
/// <param name="Query">
/// Position of the supplied vector.
/// </param>
/// <param name="Points">
/// Positions of stored records.
/// </param>
internal sealed record ProjectionResponse(
    PointResponse Query,
    IReadOnlyList<PointResponse> Points);
