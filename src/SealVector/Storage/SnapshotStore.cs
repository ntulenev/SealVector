using SealVector.Abstractions.Snapshots;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Persistence.Snapshots;

namespace SealVector.Storage;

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
        SaveTo(Open(root), new CollectionName(name), collection);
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
        return LoadFrom(Open(root), new CollectionName(name));
    }

    /// <summary>
    /// Saves an embedded collection using a caller-supplied snapshot store.
    /// </summary>
    /// <param name="store">
    /// Destination for the snapshot.
    /// </param>
    /// <param name="name">
    /// Key for the saved collection.
    /// </param>
    /// <param name="collection">
    /// Collection to capture.
    /// </param>
    public static void SaveTo(ISnapshotStore store, CollectionName name, VectorCollection collection)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(collection);
        store.Save(name, collection.Index);
    }

    /// <summary>
    /// Opens a collection from the supplied store without requiring a filesystem path.
    /// </summary>
    /// <param name="store">
    /// Source of the snapshot.
    /// </param>
    /// <param name="name">
    /// Key of the saved collection.
    /// </param>
    public static VectorCollection LoadFrom(ISnapshotStore store, CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(name);
        return new VectorCollection(store.Load(name));
    }

    private static ISnapshotStore Open(string root) => new FileSnapshotStore(root);
}
