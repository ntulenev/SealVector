using SealVector;

namespace Sports;

/// <summary>
/// Reads the fixed corpus and persists validated embedding batches.
/// </summary>
internal interface ISportsStore
{
    /// <summary>
    /// Loads the labeled reference data.
    /// </summary>
    /// <param name="token">
    /// Cancels file access.
    /// </param>
    Task<Corpus> LoadCorpusAsync(CancellationToken token);

    /// <summary>
    /// Reads private translation inputs in team order.
    /// </summary>
    /// <param name="token">
    /// Cancels file access.
    /// </param>
    Task<string[]> LoadTranslationsAsync(CancellationToken token);

    /// <summary>
    /// Loads matching coordinates without contacting a provider.
    /// </summary>
    /// <param name="space">
    /// Required model and width.
    /// </param>
    /// <param name="labels">
    /// Original labels in order.
    /// </param>
    /// <param name="translations">
    /// Expected translated rows after the labels, zero for a base batch.
    /// </param>
    /// <param name="token">
    /// Cancels file access.
    /// </param>
    Task<EmbeddingBatch> ReadAsync(VectorSpace space, IReadOnlyList<string> labels, int translations,
        CancellationToken token);

    /// <summary>
    /// Publishes a complete batch after validating its shape.
    /// </summary>
    /// <param name="replay">
    /// Submitted labels, model and provider response.
    /// </param>
    /// <param name="translations">
    /// Additional translation vectors, excluded from the public labels.
    /// </param>
    /// <param name="token">
    /// Cancels the pending write.
    /// </param>
    Task SaveAsync(Replay replay, int translations, CancellationToken token);
}
