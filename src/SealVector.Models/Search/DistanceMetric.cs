namespace SealVector.Models.Search;

/// <summary>
/// Defines the score and its preferred direction.
/// </summary>
public enum DistanceMetric
{
    /// <summary>
    /// Prefer similar directions.
    /// </summary>
    Cosine,
    /// <summary>
    /// Prefer larger inner products.
    /// </summary>
    DotProduct,
    /// <summary>
    /// Prefer smaller straight-line distances.
    /// </summary>
    Euclidean
}
