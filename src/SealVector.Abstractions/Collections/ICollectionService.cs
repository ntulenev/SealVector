using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace SealVector.Abstractions.Collections;

/// <summary>
/// Manages collections without handing a mutable index to the caller.
/// </summary>
public interface ICollectionService
{
    /// <summary>
    /// Lists the current definitions and record counts.
    /// </summary>
    ImmutableArray<CollectionSummary> List();

    /// <summary>
    /// Creates an empty collection within the interactive size limit.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    /// <param name="spec">
    /// Vector space and indexing policy.
    /// </param>
    void Create(CollectionName name, CollectionSpec spec);

    /// <summary>
    /// Removes a collection and reports whether it existed.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    bool Drop(CollectionName name);
}
