using System.Text.Json;

using SealVector.Models.Collections;

namespace SealVector.Persistence.Snapshots;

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
internal sealed record SnapshotHeader(int Version, CollectionSpec Spec, int Count, Guid Generation)
{
    /// <summary>
    /// Validates the snapshot identity before opening any generation files.
    /// </summary>
    /// <param name="json">
    /// Manifest text.
    /// </param>
    /// <param name="version">
    /// Storage version understood by the reader.
    /// </param>
    /// <param name="format">
    /// Snapshot serialization settings.
    /// </param>
    internal static SnapshotHeader Read(string json, int version, JsonSerializerOptions format)
    {
        var header = JsonSerializer.Deserialize<SnapshotHeader>(json, format);
        if (header?.Version != version || header.Count < 0 || header.Spec?.Space is null
            || header.Generation == Guid.Empty)
        {
            throw new InvalidDataException("Unknown or incomplete snapshot.");
        }
        return header;
    }
}
