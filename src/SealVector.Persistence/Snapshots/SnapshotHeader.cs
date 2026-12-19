namespace SealVector;

/// <summary>
/// Describes a complete generation of one collection.
/// </summary>
/// <param name="Version">
/// Storage format version.
/// </param>
/// <param name="Spec">
/// Vector space and search configuration.
/// </param>
/// <param name="Count">
/// Number of vector and metadata rows.
/// </param>
/// <param name="Generation">
/// Directory of the committed files.
/// </param>
internal sealed record SnapshotHeader(int Version, CollectionSpec Spec, int Count, Guid Generation);
