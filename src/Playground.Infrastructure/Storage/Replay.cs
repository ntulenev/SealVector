using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Storage;

/// <summary>
/// Model-bound replay of a single sports batch.
/// </summary>
/// <param name="Space">
/// Model and dimensions.
/// </param>
/// <param name="Labels">
/// Inputs in submission order.
/// </param>
/// <param name="Batch">
/// Stored vectors and original token usage.
/// </param>
internal sealed record Replay(VectorSpace Space, string[] Labels, EmbeddingBatch Batch);
