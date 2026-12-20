namespace SealVector.Models.Embeddings;

/// <summary>
/// Embedding sources available to a collection.
/// </summary>
/// <param name="Live">
/// Whether the configured provider can embed new labels.
/// </param>
/// <param name="Replay">
/// Whether captured vectors match the collection space.
/// </param>
public sealed record EmbeddingAvailability(
    bool Live,
    bool Replay);
