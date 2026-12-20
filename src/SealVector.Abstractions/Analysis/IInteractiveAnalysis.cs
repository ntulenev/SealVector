using System.Collections.Immutable;

using SealVector.Models.Analysis;
using SealVector.Models.Collections;

namespace SealVector.Abstractions.Analysis;

/// <summary>
/// Extends collection analysis with a transient query point.
/// </summary>
public interface IInteractiveAnalysis : ICollectionAnalysis
{
    /// <summary>
    /// Projects the query and stored records together without saving the query.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    /// <param name="query">
    /// Coordinates in the collection vector space.
    /// </param>
    QueryProjection ProjectQuery(CollectionName name, ImmutableArray<float> query);
}
