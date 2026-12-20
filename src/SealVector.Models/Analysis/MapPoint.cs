namespace SealVector.Models.Analysis;

/// <summary>
/// Point in a centered PCA projection.
/// </summary>
/// <param name="Id">
/// Document key.
/// </param>
/// <param name="X">
/// First principal component.
/// </param>
/// <param name="Y">
/// Second principal component.
/// </param>
public sealed record MapPoint(
    string Id,
    double X,
    double Y);
