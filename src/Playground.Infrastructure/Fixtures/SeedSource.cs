using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Storage;
using Playground.Models.Seeding;

using SealVector.Models.Collections;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Converts the bundled sports file to immutable catalog inputs.
/// </summary>
internal sealed class SeedSource : ISeedSource
{
    /// <inheritdoc/>
    public SeedCollections Read()
    {
        const string CORPUS = "corpus.json";
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, CORPUS));
        var sports = SportsData.Read(file);
        return new SeedCollections([.. sports.Teams.Select(Map)], [.. sports.Championships.Select(Map)],
            [.. sports.Players.Select(Map)]);
    }

    private static VectorInput Map(CorpusRow row) =>
        new(new RecordId(CorpusRow.Check(row.Id)), row.Text, row.Metadata);
}
