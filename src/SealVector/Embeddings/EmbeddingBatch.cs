namespace SealVector;

/// <summary>Transfers ownership of the ordered embedding buffers to the caller.</summary>
/// <param name="Vectors">One buffer for each input.</param>
/// <param name="InputTokens">Total prompt tokens charged for this batch.</param>
public sealed record EmbeddingBatch(float[][] Vectors, int InputTokens);
