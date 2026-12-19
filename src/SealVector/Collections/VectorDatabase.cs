using System.Collections.Concurrent;

namespace SealVector;

/// <summary>In-memory registry of independently searchable collections.</summary>
public sealed class VectorDatabase : IVectorDatabase
{
    /// <inheritdoc/>
    public string[] Names() => _collections.Keys.Select(key => key.Value).Order(StringComparer.Ordinal).ToArray();

    /// <inheritdoc/>
    public VectorCollection Create(string name, CollectionSpec spec)
    {
        var key = new CollectionName(name);
        var collection = new VectorCollection(spec);
        if (!_collections.TryAdd(key, collection))
        {
            throw new InvalidOperationException("Collection already exists.");
        }
        return collection;
    }

    /// <inheritdoc/>
    public VectorCollection Open(string name) => _collections[new CollectionName(name)];

    /// <inheritdoc/>
    public bool Drop(string name) => _collections.TryRemove(new CollectionName(name), out _);

    private readonly ConcurrentDictionary<CollectionName, VectorCollection> _collections = new();
}
