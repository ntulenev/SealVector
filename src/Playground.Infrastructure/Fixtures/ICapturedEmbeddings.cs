using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Provides read-only access to the captured model outputs.
/// </summary>
internal interface ICapturedEmbeddings
{
    /// <summary>
    /// Gets the labels available for local replay.
    /// </summary>
    IReadOnlyList<string> Labels { get; }

    /// <summary>
    /// Gets the model and vector width shared by the captured labels.
    /// </summary>
    VectorSpace Space { get; }

    /// <summary>
    /// Looks up the recorded coordinates if the space and label match.
    /// </summary>
    /// <param name="space">
    /// Requested vector space.
    /// </param>
    /// <param name="label">
    /// Source name.
    /// </param>
    /// <param name="vector">
    /// Read-only coordinates on success.
    /// </param>
    bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector);
}
