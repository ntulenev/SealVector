using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace Playground.Models.Seeding;

/// <summary>
/// Canonical sports documents to embed before opening the catalog to queries.
/// </summary>
/// <param name="Teams">
/// Club and national team labels.
/// </param>
/// <param name="Championships">
/// Championship labels and attributes.
/// </param>
/// <param name="Players">
/// Roster entries with team and position metadata.
/// </param>
internal sealed record SeedCollections(
    ImmutableArray<VectorInput> Teams,
    ImmutableArray<VectorInput> Championships,
    ImmutableArray<VectorInput> Players);
