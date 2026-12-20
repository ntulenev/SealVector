namespace SealVector.Embeddings.Protocol;

/// <summary>
/// One indexed response item.
/// </summary>
/// <param name="Index">
/// Position in the original input array.
/// </param>
/// <param name="Embedding">
/// Float coordinates.
/// </param>
internal sealed record EmbeddingItem(int? Index, float[]? Embedding);
