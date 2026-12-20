using System.Collections.Concurrent;
using System.Collections.Immutable;

using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;

namespace SealVector.Collections;

/// <summary>
/// Shares one in-memory catalog between embedded callers and typed application services.
/// </summary>
public sealed class VectorDatabase : IVectorDatabase, IVectorCatalog
{
    /// <inheritdoc/>
    public string[] Names() => _collections.Keys.Select(key => key.Value).Order(StringComparer.Ordinal).ToArray();

    /// <inheritdoc/>
    public VectorCollection Create(string name, CollectionSpec spec) => Add(new CollectionName(name), spec);

    /// <inheritdoc/>
    public VectorCollection Open(string name) => _collections[new CollectionName(name)];

    /// <inheritdoc/>
    public bool Drop(string name) => Remove(new CollectionName(name));

    ImmutableArray<CollectionSummary> IVectorCatalog.List() =>
        [.. _collections.ToArray().OrderBy(pair => pair.Key.Value, StringComparer.Ordinal)
            .Select(pair => new CollectionSummary(pair.Key, pair.Value.Spec, pair.Value.Count))];

    VectorIndex IVectorCatalog.Create(CollectionName name, CollectionSpec spec) => Add(name, spec).Index;

    VectorIndex IIndexLookup.Open(CollectionName name) => _collections[name].Index;

    bool IVectorCatalog.Drop(CollectionName name) => Remove(name);

    private VectorCollection Add(CollectionName name, CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(name);
        var collection = new VectorCollection(spec);
        if (!_collections.TryAdd(name, collection))
        {
            throw new InvalidOperationException("Collection already exists.");
        }
        return collection;
    }

    private bool Remove(CollectionName name)
    {
        if (!_collections.TryGetValue(name, out var current))
        {
            return false;
        }
        current.Index.Detach();
        return _collections.TryRemove(new KeyValuePair<CollectionName, VectorCollection>(name, current));
    }

    private readonly ConcurrentDictionary<CollectionName, VectorCollection> _collections = new();
}
