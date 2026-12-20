using System.Text.Json;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Seed collections.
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
internal sealed record SportsData(
    SeedRecord[] Teams,
    SeedRecord[] Championships,
    SeedRecord[] Players)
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
        var data = JsonSerializer.Deserialize<SportsData>(stream, JsonSerializerOptions.Web);
        if (data?.Teams is null || data.Championships is null || data.Players is null)
        {
            throw new InvalidDataException("Missing sports dataset sections.");
        }
        foreach (var row in data.Teams.Concat(data.Championships).Concat(data.Players))
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Id) || string.IsNullOrWhiteSpace(row.Text))
            {
                throw new InvalidDataException("Missing sports document identity or label.");
            }
        }
        return data;
    }
}
