using SealVector.Models.Embeddings;

namespace SealVector.Embeddings.Protocol;

/// <summary>
/// Validates a batch against its request before exposing any vectors.
/// </summary>
public interface IEmbeddingDecoder
{
    /// <summary>
    /// Restores input order using the provider's index field.
    /// </summary>
    /// <param name="content">
    /// JSON response.
    /// </param>
    /// <param name="count">
    /// Number of inputs.
    /// </param>
    /// <param name="dimensions">
    /// Requested width.
    /// </param>
    /// <param name="token">
    /// Cancels deserialization.
    /// </param>
    Task<EmbeddingBatch> DecodeAsync(HttpContent content, int count, int dimensions, CancellationToken token);
}
