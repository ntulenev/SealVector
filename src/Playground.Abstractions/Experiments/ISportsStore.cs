using Playground.Models.Experiments;
using Playground.Models.Roster;

using SealVector.Models.Embeddings;

namespace Playground.Abstractions.Experiments;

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
    Task<EmbeddingBatch> ReadAsync(VectorSpace space, IReadOnlyList<string> labels,
        TranslationCount translations, CancellationToken token);

    /// <summary>
    /// Publishes a complete batch after validating its shape.
    /// </summary>
    /// <param name="space">
    /// Vector space used to generate the batch.
    /// </param>
    /// <param name="labels">
    /// Public input labels in order, excluding private translations.
    /// </param>
    /// <param name="batch">
    /// Generated vectors and original provider usage.
    /// </param>
    /// <param name="translations">
    /// Additional translation vectors, excluded from the public labels.
    /// </param>
    /// <param name="token">
    /// Cancels the pending write.
    /// </param>
    Task SaveAsync(VectorSpace space, IReadOnlyList<string> labels, EmbeddingBatch batch,
        TranslationCount translations, CancellationToken token);
}
