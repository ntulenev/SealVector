namespace SealVector.Models.Search;

/// <summary>
/// Strategy used to select rows before exact scoring.
/// </summary>
public enum IndexType
{
    /// <summary>
    /// Complete scan.
    /// </summary>
    Flat,
    /// <summary>
    /// Probe selected K-Means partitions.
    /// </summary>
    Ivf,
    /// <summary>
    /// Hierarchical navigable small-world graph.
    /// </summary>
    Hnsw
}
