using SealVector.Models.Embeddings;

namespace SealVector.Abstractions.Embeddings;

/// <summary>
/// Converts text to coordinates in a named model space.
/// </summary>
public interface IEmbeddingProvider
{
    /// <summary>
    /// Embeds a batch, preserving order and reporting total input usage.
    /// </summary>
    /// <param name="space">
    /// Model and output width.
    /// </param>
    /// <param name="texts">
    /// Labels in input order.
    /// </param>
    /// <param name="token">
    /// Cancels the underlying request.
    /// </param>
    Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts, CancellationToken token);

    /// <summary>
    /// Embeds a single query with the same model as its documents.
    /// </summary>
    /// <param name="space">
    /// Model and output width.
    /// </param>
    /// <param name="text">
    /// Query text.
    /// </param>
    /// <param name="token">
    /// Cancels the underlying request.
    /// </param>
    Task<EmbeddingBatch> GenerateAsync(VectorSpace space, string text, CancellationToken token) =>
        GenerateBatchAsync(space, [text], token);
}
