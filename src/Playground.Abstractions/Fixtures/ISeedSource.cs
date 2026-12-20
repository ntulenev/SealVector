using Playground.Models.Seeding;

namespace Playground.Abstractions.Fixtures;

/// <summary>
/// Provides the canonical documents used to initialize a sports catalog.
/// </summary>
internal interface ISeedSource
{
    /// <summary>
    /// Reads a complete snapshot before any collections are created.
    /// </summary>
    SeedCollections Read();
}
