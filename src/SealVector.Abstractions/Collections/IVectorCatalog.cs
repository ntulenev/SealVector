using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace SealVector.Abstractions.Collections;

/// <summary>
/// Manages the lifetime of named vector indexes.
/// </summary>
public interface IVectorCatalog : IIndexLookup
{
    /// <summary>
    /// Captures the current names and definitions without further lookups.
    /// </summary>
    ImmutableArray<CollectionSummary> List();

    /// <summary>
    /// Creates a unique named index.
    /// </summary>
    /// <param name="name">
    /// Validated collection name.
    /// </param>
    /// <param name="spec">
    /// Fixed space and index parameters.
    /// </param>
    VectorIndex Create(CollectionName name, CollectionSpec spec);

    /// <summary>
    /// Removes the index if present.
    /// </summary>
    /// <param name="name">
    /// Validated collection name.
    /// </param>
    bool Drop(CollectionName name);
}
