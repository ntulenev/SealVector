using System.Text.Json;

namespace Playground.Infrastructure.Storage;

/// <summary>
/// Canonical collection rows shared by the web seed and experiment fixtures.
/// </summary>
/// <param name="Teams">
/// Football and basketball clubs.
/// </param>
/// <param name="Championships">
/// Competition names.
/// </param>
/// <param name="Players">
/// Fictional players.
/// </param>
internal record SportsData(
    CorpusRow[] Teams,
    CorpusRow[] Championships,
    CorpusRow[] Players)
{
    /// <summary>
    /// Reads the sports seed records from a corpus stream.
    /// </summary>
    /// <param name="stream">
    /// Stream containing the bundled fixture.
    /// </param>
    internal static SportsData Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var data = JsonSerializer.Deserialize<SportsData>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Empty sports dataset.");
        data.ValidateCollections();
        return data;
    }

    /// <summary>
    /// Checks the sections and document keys required by both hosts.
    /// </summary>
    protected void ValidateCollections()
    {
        if (Teams is null || Championships is null || Players is null)
        {
            throw new InvalidDataException("Missing sports dataset sections.");
        }
        foreach (var row in Teams.Concat(Championships).Concat(Players))
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Id) || string.IsNullOrWhiteSpace(row.Text))
            {
                throw new InvalidDataException("Missing sports document identity or label.");
            }
        }
    }
}
