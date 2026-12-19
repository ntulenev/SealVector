using SealVector;

namespace Playground;

/// <summary>
/// Provides read-only access to the captured model outputs.
/// </summary>
internal interface ICapturedEmbeddings
{
    IReadOnlyList<string> Labels { get; }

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
