namespace Playground.Routing.Transport;

/// <summary>
/// A collection listed by the catalog endpoint.
/// </summary>
/// <param name="Name">
/// Collection name.
/// </param>
/// <param name="Spec">
/// Configuration used for this collection.
/// </param>
/// <param name="Count">
/// Number of live records.
/// </param>
internal sealed record CollectionResponse(
    string Name,
    CollectionDto Spec,
    int Count);
