namespace SealVector.Models.Embeddings;

/// <summary>
/// Transfers ownership of the ordered embedding buffers to the caller.
/// </summary>
/// <param name="Vectors">
/// One buffer for each input.
/// </param>
/// <param name="InputTokens">
/// Total prompt tokens charged for this batch.
/// </param>
public sealed record EmbeddingBatch(float[][] Vectors, int InputTokens)
{
    /// <summary>
    /// Gets whether the live provider reused every requested label from memory.
    /// </summary>
    public bool CacheHit { get; init; }

    /// <summary>
    /// Identifies the provider or stored representation that supplied the vector.
    /// </summary>
    public EmbeddingSource Source { get; init; }

    /// <summary>
    /// Rejects missing, nonfinite or incorrectly sized provider results.
    /// </summary>
    /// <param name="space">
    /// Requested vector space.
    /// </param>
    /// <param name="count">
    /// Number of submitted labels.
    /// </param>
    public void Validate(VectorSpace space, int count)
    {
        ArgumentNullException.ThrowIfNull(space);
        if (InputTokens < 0 || Vectors?.Length != count ||
            Vectors.Any(v => v?.Length != space.Dimensions || v.Any(x => !float.IsFinite(x))))
        {
            throw new InvalidDataException("Embedding response does not match the request.");
        }
    }
}
