using SealVector.Models.Embeddings;

namespace SealVector.Abstractions.Embeddings;

/// <summary>
/// Describes configured embedding sources without sending a provider request.
/// </summary>
public interface IEmbeddingDirectory
{
    /// <summary>
    /// Gets the captured labels available for suggestions.
    /// </summary>
    IReadOnlyList<string> Labels { get; }

    /// <summary>
    /// Reports which sources support this model and width.
    /// </summary>
    /// <param name="space">
    /// Target embedding space.
    /// </param>
    EmbeddingAvailability Describe(VectorSpace space);
}
