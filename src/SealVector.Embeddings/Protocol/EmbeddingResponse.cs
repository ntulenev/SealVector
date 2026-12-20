namespace SealVector.Embeddings.Protocol;

/// <summary>
/// Wire response for a single embedding batch.
/// </summary>
/// <param name="Data">
/// Indexed vectors.
/// </param>
/// <param name="Usage">
/// Provider accounting.
/// </param>
internal sealed record EmbeddingResponse(EmbeddingItem[]? Data, TokenUsage? Usage);
