using System.Text.Json;

namespace SealVector;

/// <summary>Publishes immutable binary generations by replacing a small manifest last.</summary>
public static class SnapshotStore
{
    /// <summary>Persists one consistent snapshot, preserving the previous generation.</summary>
    /// <param name="root">Trusted database folder.</param>
    /// <param name="name">Collection name.</param>
    /// <param name="collection">Source collection.</param>
    public static void Save(string root, string name, VectorCollection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(name);
        var directory = DirectoryFor(root, new CollectionName(name));
        var records = collection.Snapshot();
        var header = new SnapshotHeader(VERSION, collection.Spec, records.Length, Guid.NewGuid());
        var path = Path.Combine(directory, header.Generation.ToString());
        Directory.CreateDirectory(path);
        using (var vectors = new BinaryWriter(File.Create(Path.Combine(path, VECTORS))))
        using (var metadata = new StreamWriter(Path.Combine(path, LABELS)))
        {
            vectors.Write(MAGIC);
            vectors.Write(header.Version);
            vectors.Write(header.Spec.Space.Dimensions);
            vectors.Write(header.Count);
            for (var i = 0; i < records.Length; i++)
            {
                var row = records[i];
                foreach (var value in row.Vector)
                {
                    vectors.Write(value);
                }
                metadata.WriteLine(JsonSerializer.Serialize(new StoredLabel(i, row.Id, row.Text, row.Metadata)));
            }
        }
        if (collection.Spec.Index != IndexType.Flat)
        {
            // Build from active rows only so a persisted graph contains no deleted vectors.
            using var index = new BinaryWriter(File.Create(Path.Combine(path, INDEX)));
            index.Write(header.Generation.ToByteArray());
            if (collection.Spec.Index == IndexType.Ivf)
            {
                new IvfIndex(records, collection.Spec.Clusters).Write(index, records);
            }
            else
            {
                new HnswIndex(collection.Spec, records).Write(index, records);
            }
        }
        var pending = Path.Combine(path, MANIFEST);
        File.WriteAllText(pending, JsonSerializer.Serialize(header));
        File.Move(pending, Path.Combine(directory, MANIFEST), true);
    }

    /// <summary>Rebuilds a collection from a trusted snapshot without a provider.</summary>
    /// <param name="root">Database folder.</param>
    /// <param name="name">Collection name.</param>
    public static VectorCollection Load(string root, string name)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(name);
        var directory = DirectoryFor(root, new CollectionName(name));
        var header = JsonSerializer.Deserialize<SnapshotHeader>(File.ReadAllText(Path.Combine(directory, MANIFEST)));
        if (header?.Version != VERSION || header.Count < 0 || header.Spec?.Space is null)
        {
            throw new InvalidDataException("Unknown or incomplete snapshot.");
        }
        var path = Path.Combine(directory, header.Generation.ToString());
        using var vectors = new BinaryReader(File.OpenRead(Path.Combine(path, VECTORS)));
        using var metadata = File.OpenText(Path.Combine(path, LABELS));
        var width = header.Spec.Space.Dimensions;
        if (vectors.ReadUInt32() != MAGIC || vectors.ReadInt32() != VERSION || vectors.ReadInt32() != width
            || vectors.ReadInt32() != header.Count || vectors.BaseStream.Length - vectors.BaseStream.Position
            != checked((long)header.Count * width * sizeof(float)))
        {
            throw new InvalidDataException("Vector file does not match the manifest.");
        }
        var collection = new VectorCollection(header.Spec);
        var buffer = header.Count > 0 ? new float[width] : [];
        for (var i = 0; i < header.Count; i++)
        {
            var label = JsonSerializer.Deserialize<StoredLabel>(
                metadata.ReadLine() ?? throw new EndOfStreamException());
            if (label?.Position != i || label.Metadata is null || collection.Get(label.Id) is not null)
            {
                throw new InvalidDataException("Missing, duplicate or reordered metadata.");
            }
            for (var j = 0; j < width; j++)
            {
                buffer[j] = vectors.ReadSingle();
            }
            collection.UpsertVector(new VectorRecord(label.Id, label.Text, buffer, label.Metadata));
        }
        if (metadata.ReadLine() is not null)
        {
            throw new InvalidDataException("Unexpected trailing metadata.");
        }
        var indexPath = Path.Combine(path, INDEX);
        if (header.Spec.Index != IndexType.Flat && File.Exists(indexPath))
        {
            try
            {
                using var index = new BinaryReader(File.OpenRead(indexPath));
                var generation = header.Generation.ToByteArray();
                if (index.ReadBytes(generation.Length).SequenceEqual(generation))
                {
                    collection.Index.RestoreIndex(index);
                }
            }
            catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
            {
                collection.Rebuild();
            }
        }
        return collection;
    }

    private static string DirectoryFor(string root, CollectionName name) => Path.Combine(root, name.Value);

    private const string INDEX = "index.bin";
    private const int VERSION = 1;
    private const uint MAGIC = 0x31564553;
    private const string MANIFEST = "collection.json";
    private const string VECTORS = "vectors.bin";
    private const string LABELS = "metadata.jsonl";
}
