namespace SealVector;

/// <summary>
/// Publishes immutable binary generations by replacing a small manifest last.
/// </summary>
public static class SnapshotStore
{
    /// <summary>
    /// Persists one consistent snapshot, preserving the previous generation.
    /// </summary>
    /// <param name="root">
    /// Trusted database folder.
    /// </param>
    /// <param name="name">
    /// Collection name.
    /// </param>
    /// <param name="collection">
    /// Source collection.
    /// </param>
    public static void Save(string root, string name, VectorCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(name);
        Open(root).Save(new CollectionName(name), collection.Index);
    }

    /// <summary>
    /// Rebuilds a collection from a trusted snapshot without a provider.
    /// </summary>
    /// <param name="root">
    /// Database folder.
    /// </param>
    /// <param name="name">
    /// Collection name.
    /// </param>
    public static VectorCollection Load(string root, string name)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(name);
        return new VectorCollection(Open(root).Load(new CollectionName(name)));
    }

    private static ISnapshotStore Open(string root) => new FileSnapshotStore(root);
}
