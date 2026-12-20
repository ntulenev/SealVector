using System.Text.Json;

using SealVector.Models.Collections;

namespace SealVector.Persistence.Snapshots;

/// <summary>
/// Metadata for one row at a known vector ordinal.
/// </summary>
/// <param name="Position">
/// Zero-based vector ordinal.
/// </param>
/// <param name="Id">
/// Record key.
/// </param>
/// <param name="Text">
/// Source label.
/// </param>
/// <param name="Metadata">
/// User attributes.
/// </param>
internal sealed record StoredLabel(int Position, string Id, string Text, IReadOnlyDictionary<string, string> Metadata)
{
    /// <summary>
    /// Reads the next label and checks its position and identity against the restored rows.
    /// </summary>
    /// <param name="metadata">
    /// Reader positioned at the next metadata line.
    /// </param>
    /// <param name="collection">
    /// Partially restored collection.
    /// </param>
    /// <param name="format">
    /// Snapshot serialization settings.
    /// </param>
    internal static StoredLabel Read(TextReader metadata, VectorIndex collection, JsonSerializerOptions format)
    {
        var line = metadata.ReadLine() ?? throw new EndOfStreamException();
        var label = JsonSerializer.Deserialize<StoredLabel>(line, format);
        if (label?.Position != collection.Count || label.Metadata is null || string.IsNullOrWhiteSpace(label.Id)
            || collection.Get(new RecordId(label.Id)) is not null)
        {
            throw new InvalidDataException("Missing, duplicate or reordered metadata.");
        }
        return label;
    }
}
