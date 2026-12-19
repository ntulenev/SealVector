namespace Playground.Routing.Transport;

/// <summary>
/// Collection settings in the HTTP contract.
/// </summary>
/// <param name="Space">
/// Model and vector size.
/// </param>
/// <param name="Metric">
/// Distance metric code.
/// </param>
/// <param name="Index">
/// Index strategy code.
/// </param>
/// <param name="Clusters">
/// IVF cluster count.
/// </param>
/// <param name="NProbe">
/// Number of IVF lists to visit.
/// </param>
/// <param name="M">
/// Graph connectivity.
/// </param>
/// <param name="EfConstruction">
/// Build candidate width.
/// </param>
/// <param name="EfSearch">
/// Search candidate width.
/// </param>
internal sealed record CollectionDto(
    SpaceDto Space,
    int Metric = 0,
    int Index = 0,
    int Clusters = 8,
    int NProbe = 2,
    int M = 12,
    int EfConstruction = 64,
    int EfSearch = 32);
