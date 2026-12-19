namespace Playground.Routing.Transport;

/// <summary>
/// Embedding space in a collection request or response.
/// </summary>
/// <param name="Model">
/// Model identifier.
/// </param>
/// <param name="Dimensions">
/// Coordinates per vector.
/// </param>
internal sealed record SpaceDto(
    string Model,
    int Dimensions);
