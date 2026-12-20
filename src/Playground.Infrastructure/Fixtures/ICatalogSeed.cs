using SealVector.Abstractions.Collections;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Initializes an empty catalog owned by the current web host.
/// </summary>
internal interface ICatalogSeed
{
    /// <summary>
    /// Populates the initial sports collections.
    /// </summary>
    /// <param name="catalog">
    /// Empty host catalog.
    /// </param>
    void Populate(IVectorCatalog catalog);
}
