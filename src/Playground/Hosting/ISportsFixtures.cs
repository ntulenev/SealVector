using SealVector;

namespace Playground;

/// <summary>Provides seed documents and immutable replay access.</summary>
internal interface ISportsFixtures
{
    IReadOnlyList<string> Labels { get; }

    /// <summary>Builds a fresh catalog of sports collections.</summary>
    IVectorDatabase Create();

    /// <summary>Copies the recorded coordinates if the space and label match.</summary>
    /// <param name="space">Requested vector space.</param>
    /// <param name="label">Source name.</param>
    /// <param name="vector">Independent vector buffer on success.</param>
    bool TryCopy(VectorSpace space, string label, out float[] vector);
}
