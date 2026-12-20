using System.Collections.Immutable;

using SealVector.Models.Analysis;
using SealVector.Models.Collections;

namespace SealVector.Abstractions.Analysis;

/// <summary>
/// Interactive analysis of one bounded, stable snapshot.
/// </summary>
public interface ICollectionAnalysis
{
    /// <summary>
    /// Projects the records onto two principal components.
    /// </summary>
    /// <param name="name">
    /// Source collection.
    /// </param>
    ImmutableArray<MapPoint> Project(CollectionName name);

    /// <summary>
    /// Compares indexes against the same query sample.
    /// </summary>
    /// <param name="name">
    /// Source collection.
    /// </param>
    ImmutableArray<Measurement> Compare(CollectionName name);
}
