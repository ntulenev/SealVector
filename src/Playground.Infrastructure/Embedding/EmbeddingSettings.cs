namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Selects the available sources for the current host.
/// </summary>
/// <param name="Live">
/// Whether the host permits live embeddings.
/// </param>
internal sealed record EmbeddingSettings(
    bool Live);
