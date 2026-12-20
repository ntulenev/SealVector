using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace SealVector.Abstractions.Collections;

/// <summary>
/// Reads and removes records in an existing collection.
/// </summary>
public interface IRecordService
{
    /// <summary>
    /// Finds a single record or returns null when the key is absent.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    /// <param name="id">
    /// Record key within the collection.
    /// </param>
    VectorRecord? Find(CollectionName name, RecordId id);

    /// <summary>
    /// Returns a stable snapshot of the active records.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    ImmutableArray<VectorRecord> List(CollectionName name);

    /// <summary>
    /// Removes a record and reports whether it existed.
    /// </summary>
    /// <param name="name">
    /// Registered collection name.
    /// </param>
    /// <param name="id">
    /// Record key within the collection.
    /// </param>
    bool Delete(CollectionName name, RecordId id);
}
