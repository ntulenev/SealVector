namespace Playground.Models.Embedding;

/// <summary>
/// Selects the available sources for the current host.
/// </summary>
/// <param name="Live">
/// Whether the host permits live embeddings.
/// </param>
internal sealed record EmbeddingSettings(bool Live)
{
    /// <summary>
    /// Selects the offline character trigram model without consulting captured or hosted providers.
    /// </summary>
    internal const string LOCAL_MODEL = "local-trigrams";
}
