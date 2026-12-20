using System.Collections.Immutable;

using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;

namespace SealVector.Logic.Collections;

/// <summary>
/// Runs record operations against the collection registered at the time of each call.
/// </summary>
public sealed class RecordService : IRecordService
{
    /// <summary>
    /// Connects record operations to existing collections.
    /// </summary>
    /// <param name="lookup">
    /// Resolves the named collection.
    /// </param>
    public RecordService(IIndexLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        _lookup = lookup;
    }

    /// <inheritdoc/>
    public VectorRecord? Find(CollectionName name, RecordId id)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(id);
        return _lookup.Open(name).Get(id);
    }

    /// <inheritdoc/>
    public ImmutableArray<VectorRecord> List(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _lookup.Open(name).Snapshot();
    }

    /// <inheritdoc/>
    public bool Delete(CollectionName name, RecordId id)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(id);
        return _lookup.Open(name).Delete(id);
    }

    private readonly IIndexLookup _lookup;
}
