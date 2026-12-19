using System.Text.Json;

using SealVector;
using SealVector.Client;

namespace Playground;

/// <summary>Pairs the sports corpus with captured vectors during catalog creation.</summary>
internal sealed class SportsSeed : ICatalogSeed
{
    /// <summary>Uses the same replay as the provider router.</summary>
    /// <param name="fixtures">Read-only embeddings.</param>
    public SportsSeed(ICapturedEmbeddings fixtures)
    {
        ArgumentNullException.ThrowIfNull(fixtures);
        _fixtures = fixtures;
    }

    /// <inheritdoc/>
    public void Populate(IVectorCatalog catalog)
    {
        const string CORPUS = "corpus.json";
        ArgumentNullException.ThrowIfNull(catalog);
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, CORPUS));
        var sports = JsonSerializer.Deserialize<SportsData>(file, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing sports dataset.");
        Add(catalog, "teams", sports.Teams);
        Add(catalog, "championships", sports.Championships);
        Add(catalog, "players", sports.Players);
    }

    private void Add(IVectorCatalog catalog, string name, IEnumerable<Document> rows)
    {
        var index = catalog.Create(new CollectionName(name), new CollectionSpec(_fixtures.Space));
        index.UpsertBatch(rows.Select(ToRecord));
    }

    private VectorRecord ToRecord(Document row)
    {
        if (!_fixtures.TryGet(_fixtures.Space, row.Text, out var vector))
        {
            throw new InvalidDataException("Missing vector for a sports document.");
        }
        return new VectorRecord(row.Id, row.Text, vector, row.Metadata);
    }

    private readonly ICapturedEmbeddings _fixtures;
}
