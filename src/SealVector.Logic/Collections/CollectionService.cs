using System.Collections.Immutable;

using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;

namespace SealVector.Logic.Collections;

/// <summary>
/// Applies interactive collection limits before changing catalog membership.
/// </summary>
public sealed class CollectionService : ICollectionService
{
    /// <summary>
    /// Connects collection operations to the host catalog.
    /// </summary>
    /// <param name="catalog">
    /// Catalog that owns the active collections.
    /// </param>
    public CollectionService(IVectorCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    /// <inheritdoc/>
    public ImmutableArray<CollectionSummary> List() => _catalog.List();

    /// <inheritdoc/>
    public void Create(CollectionName name, CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(spec.Space);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(spec.Space.Dimensions, MAX_WIDTH);
        _catalog.Create(name, spec);
    }

    /// <inheritdoc/>
    public bool Drop(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _catalog.Drop(name);
    }

    private const int MAX_WIDTH = 8192;
    private readonly IVectorCatalog _catalog;
}
