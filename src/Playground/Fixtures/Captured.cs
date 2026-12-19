using SealVector;

namespace Playground;

/// <summary>Recorded model outputs.</summary>
/// <param name="Space">Model identity.</param>
/// <param name="Labels">Source names.</param>
/// <param name="Batch">Vectors.</param>
internal sealed record Captured(
    VectorSpace Space,
    string[] Labels,
    EmbeddingBatch Batch);
