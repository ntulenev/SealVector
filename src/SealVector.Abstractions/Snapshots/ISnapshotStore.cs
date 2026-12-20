using SealVector.Models.Collections;

namespace SealVector.Abstractions.Snapshots;

/// <summary>
/// Persists and restores a collection in a configured storage location.
/// </summary>
public interface ISnapshotStore
{
    /// <summary>
    /// Publishes a complete generation under the supplied key.
    /// </summary>
    /// <param name="name">
    /// Validated snapshot name.
    /// </param>
    /// <param name="collection">
    /// Source aggregate.
    /// </param>
    void Save(CollectionName name, VectorIndex collection);

    /// <summary>
    /// Restores an independent aggregate from the latest complete generation.
    /// </summary>
    /// <param name="name">
    /// Validated snapshot name.
    /// </param>
    VectorIndex Load(CollectionName name);
}
