namespace Playground.Routing.Transport;

/// <summary>
/// A point for the vector explorer.
/// </summary>
/// <param name="Id">
/// Label key.
/// </param>
/// <param name="X">
/// Horizontal coordinate.
/// </param>
/// <param name="Y">
/// Vertical coordinate.
/// </param>
internal sealed record PointResponse(
    string Id,
    double X,
    double Y);
