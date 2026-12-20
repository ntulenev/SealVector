namespace SealVector.Models.Embeddings;

/// <summary>
/// Describes how the query coordinates were obtained.
/// </summary>
public enum EmbeddingSource
{
    /// <summary>
    /// An older host or custom provider omitted the origin.
    /// </summary>
    Unspecified,

    /// <summary>
    /// The caller supplied the query vector.
    /// </summary>
    Supplied,

    /// <summary>
    /// A local encoder generated the coordinates.
    /// </summary>
    Local,

    /// <summary>
    /// A bundled embedding matched the query.
    /// </summary>
    Replay,

    /// <summary>
    /// The host reused an embedding in memory.
    /// </summary>
    Cache,

    /// <summary>
    /// The OpenAI embedding service generated the coordinates.
    /// </summary>
    OpenAI
}
