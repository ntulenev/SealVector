using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Pairs the sports corpus with captured vectors during catalog creation.
/// </summary>
internal sealed class SportsSeed : ICatalogSeed
{
    /// <summary>
    /// Uses the same replay as the provider router.
    /// </summary>
    /// <param name="fixtures">
    /// Read-only embeddings.
    /// </param>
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
        var sports = SportsData.Read(file);
        var teams = sports.Teams.Select(ToRecord).ToArray();
        var championships = sports.Championships.Select(ToRecord).ToArray();
        var players = sports.Players.Select(ToRecord).ToArray();
        Add(catalog, "teams", teams);
        Add(catalog, "championships", championships);
        Add(catalog, "players", players);
    }

    private void Add(IVectorCatalog catalog, string name, IEnumerable<VectorRecord> rows)
    {
        var index = catalog.Create(new CollectionName(name), new CollectionSpec(_fixtures.Space));
        index.UpsertBatch(rows);
    }

    private VectorRecord ToRecord(SeedRecord row)
    {
        if (!_fixtures.TryGet(_fixtures.Space, row.Text, out var vector))
        {
            throw new InvalidDataException("Missing vector for a sports document.");
        }
        return new VectorRecord(row.Id, row.Text, vector, row.Metadata);
    }

    private readonly ICapturedEmbeddings _fixtures;
}
