using System.IO.Compression;
using System.Text.Json;

using SealVector;
using SealVector.Client;

namespace Playground;

/// <summary>Loads the bundled sports fixtures without external requests.</summary>
internal sealed class SportsSeed : ISportsFixtures
{
    /// <inheritdoc/>
    public void Populate(IVectorCatalog catalog)
    {
        const string CORPUS = "corpus.json";
        ArgumentNullException.ThrowIfNull(catalog);
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, CORPUS));
        var sports = JsonSerializer.Deserialize<SportsData>(file, JsonSerializerOptions.Web)!;
        Add(catalog, "teams", sports.Teams);
        Add(catalog, "championships", sports.Championships);
        Add(catalog, "players", sports.Players);
    }

    private static void Add(IVectorCatalog db, string name, Document[] rows)
    {
        var collection = db.Create(new CollectionName(name), new CollectionSpec(Data.Space));
        collection.UpsertBatch(rows.Select(r => new VectorRecord(r.Id, r.Text, Vectors[r.Text], r.Metadata)));
    }

    private static Captured Read()
    {
        const string BATCH = "teams.gz";
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, BATCH));
        using var gz = new GZipStream(stream, CompressionMode.Decompress);
        var data = JsonSerializer.Deserialize<Captured>(gz, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing captured vectors.");
        data.Batch.Validate(data.Space, data.Labels.Length);
        return data;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Labels => Array.AsReadOnly(Data.Labels);

    /// <inheritdoc/>
    public bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(label);
        if (space == Data.Space && Vectors.TryGetValue(label, out var saved))
        {
            vector = saved;
            return true;
        }
        vector = [];
        return false;
    }

    private static readonly Captured Data = Read();
    private static readonly IReadOnlyDictionary<string, float[]> Vectors = Data.Labels.Zip(Data.Batch.Vectors)
        .ToDictionary(x => x.First, x => x.Second, StringComparer.OrdinalIgnoreCase);
}
