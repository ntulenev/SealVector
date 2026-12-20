using SealVector.Models.Embeddings;

namespace Playground.Abstractions.Fixtures;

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

    /// <summary>
    /// Resolves a mandatory seed label in the captured vector space.
    /// </summary>
    /// <param name="label">
    /// Team, player or championship name from the seed data.
    /// </param>
    ReadOnlySpan<float> Require(string label)
    {
        if (!TryGet(Space, label, out var vector))
        {
            throw new InvalidDataException("Missing vector for a sports document.");
        }
        return vector;
    }
}
