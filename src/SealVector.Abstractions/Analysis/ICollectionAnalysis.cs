using System.Collections.Immutable;

namespace SealVector;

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
