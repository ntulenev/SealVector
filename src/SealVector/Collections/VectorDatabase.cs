using System.Collections.Concurrent;

namespace SealVector;

/// <summary>In-memory registry of independently searchable collections.</summary>
public sealed class VectorDatabase : IVectorDatabase
{
    /// <inheritdoc/>
    public string[] Names() => _collections.Keys.Order(StringComparer.Ordinal).ToArray();

    /// <inheritdoc/>
    public VectorCollection Create(string name, CollectionSpec spec)
    {
        ValidateName(name);
        var collection = new VectorCollection(spec);
        if (!_collections.TryAdd(name, collection))
        {
            throw new InvalidOperationException("Collection already exists.");
        }
        return collection;
    }

    /// <inheritdoc/>
    public VectorCollection Open(string name) => _collections[name];

    /// <inheritdoc/>
    public bool Drop(string name) => _collections.TryRemove(name, out _);

    internal static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > NAME_LIMIT || !char.IsAsciiLetterLower(name[0])
            || name.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && !SEPARATORS.Contains(c)))
        {
            throw new ArgumentException("Use a lowercase letter followed by lowercase letters, digits, - or _.");
        }
    }

    private const string SEPARATORS = "-_";
    private const int NAME_LIMIT = 64;
    private readonly ConcurrentDictionary<string, VectorCollection> _collections = new(StringComparer.Ordinal);
}
