using Playground.Abstractions.Fixtures;

using SealVector.Abstractions.Collections;
using SealVector.Models.Collections;

namespace Playground.Logic.Seeding;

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
    /// <param name="source">
    /// Validated seed documents for each sports collection.
    /// </param>
    public SportsSeed(ICapturedEmbeddings fixtures, ISeedSource source)
    {
        ArgumentNullException.ThrowIfNull(fixtures);
        ArgumentNullException.ThrowIfNull(source);
        _fixtures = fixtures;
        _source = source;
    }

    /// <inheritdoc/>
    public void Populate(IVectorCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var sports = _source.Read();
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

    private VectorRecord ToRecord(VectorInput row) =>
        row.Materialize(_fixtures.Require(row.Text));

    private readonly ISeedSource _source;
    private readonly ICapturedEmbeddings _fixtures;
}
