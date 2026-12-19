using System.Text.Json;

namespace SealVector;

/// <summary>
/// Publishes immutable binary generations by replacing a small manifest last.
/// </summary>
public sealed class FileSnapshotStore : ISnapshotStore
{
    /// <summary>
    /// Uses the supplied directory for all snapshot generations.
    /// </summary>
    /// <param name="root">
    /// Trusted database folder.
    /// </param>
    public FileSnapshotStore(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _root = root;
    }

    /// <inheritdoc/>
    public void Save(CollectionName name, VectorIndex collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(name);
        var directory = DirectoryFor(name);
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
            IndexCache.Write(index, collection.Spec, records);
        }
        var pending = Path.Combine(path, MANIFEST);
        File.WriteAllText(pending, JsonSerializer.Serialize(header));
        lock (_manifestGate)
        {
            File.Move(pending, Path.Combine(directory, MANIFEST), true);
        }
    }

    /// <inheritdoc/>
    public VectorIndex Load(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var directory = DirectoryFor(name);
        try
        {
            return ReadGeneration(directory);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException
            or EndOfStreamException or OverflowException)
        {
            throw new InvalidDataException("Malformed snapshot data.", ex);
        }
    }

    private static VectorIndex ReadGeneration(string directory)
    {
        // Windows can reject a replacement while another store holds the destination open.
        // Only serialize access to the manifest. Each published generation stays immutable.
        string json;
        lock (_manifestGate)
        {
            json = File.ReadAllText(Path.Combine(directory, MANIFEST));
        }
        var header = JsonSerializer.Deserialize<SnapshotHeader>(json, _format);
        if (header?.Version != VERSION || header.Count < 0 || header.Spec?.Space is null
            || header.Generation == Guid.Empty)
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
        var collection = new VectorIndex(header.Spec);
        var buffer = header.Count > 0 ? new float[width] : [];
        for (var i = 0; i < header.Count; i++)
        {
            var line = metadata.ReadLine() ?? throw new EndOfStreamException();
            var label = JsonSerializer.Deserialize<StoredLabel>(line, _format);
            if (label?.Position != i || label.Metadata is null || string.IsNullOrWhiteSpace(label.Id)
                || collection.Get(new RecordId(label.Id)) is not null)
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
        RestoreCache(Path.Combine(path, INDEX), header, collection);
        return collection;
    }

    private static void RestoreCache(string indexPath, SnapshotHeader header, VectorIndex collection)
    {
        if (header.Spec.Index == IndexType.Flat || !File.Exists(indexPath))
        {
            return;
        }
        try
        {
            using var index = new BinaryReader(File.OpenRead(indexPath));
            var generation = header.Generation.ToByteArray();
            if (index.ReadBytes(generation.Length).SequenceEqual(generation))
            {
                IndexCache.Restore(index, collection);
            }
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
        {
            collection.Rebuild();
        }
    }

    private string DirectoryFor(CollectionName name) => Path.Combine(_root, name.Value);

    private const string INDEX = "index.bin";
    private const int VERSION = 1;
    private const uint MAGIC = 0x31564553;
    private const string MANIFEST = "collection.json";
    private const string VECTORS = "vectors.bin";
    private const string LABELS = "metadata.jsonl";
    private static readonly JsonSerializerOptions _format = new() { RespectRequiredConstructorParameters = true };
    private static readonly Lock _manifestGate = new();
    private readonly string _root;
}
