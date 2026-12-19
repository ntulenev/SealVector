using SealVector;

namespace Playground;

/// <summary>Provides seed documents and immutable replay access.</summary>
internal interface ISportsFixtures
{
    IReadOnlyList<string> Labels { get; }

    /// <summary>Builds a fresh catalog of sports collections.</summary>
    /// <param name="catalog">Empty host catalog.</param>
    void Populate(IVectorCatalog catalog);

    /// <summary>Looks up the recorded coordinates if the space and label match.</summary>
    /// <param name="space">Requested vector space.</param>
    /// <param name="label">Source name.</param>
    /// <param name="vector">Read-only coordinates on success.</param>
    bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector);
}
