namespace SealVector.Models.Collections;

/// <summary>
/// Catalog entry at the time of enumeration.
/// </summary>
/// <param name="Name">
/// Registered name.
/// </param>
/// <param name="Spec">
/// Immutable collection definition.
/// </param>
/// <param name="Count">
/// Active record count.
/// </param>
public sealed record CollectionSummary(CollectionName Name, CollectionSpec Spec, int Count);
