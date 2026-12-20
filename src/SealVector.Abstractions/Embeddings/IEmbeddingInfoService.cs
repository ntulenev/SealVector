using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Abstractions.Embeddings;

/// <summary>
/// Answers embedding questions for the active catalog.
/// </summary>
public interface IEmbeddingInfoService
{
    /// <summary>
    /// Gets the available replay labels.
    /// </summary>
    IReadOnlyList<string> Labels { get; }

    /// <summary>
    /// Reports embedding sources for a registered collection.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    EmbeddingAvailability Describe(CollectionName name);
}
