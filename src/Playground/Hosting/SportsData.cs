using SealVector.Client;

namespace Playground;

/// <summary>Seed collections.</summary>
/// <param name="Teams">Football and basketball clubs.</param>
/// <param name="Championships">Competition names.</param>
/// <param name="Players">Fictional players.</param>
internal sealed record SportsData(
    Document[] Teams,
    Document[] Championships,
    Document[] Players);
