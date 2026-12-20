using System.Collections.Immutable;

namespace SealVector.Models.Collections;

/// <summary>
/// Immutable document with its coordinates and searchable attributes.
/// </summary>
public sealed class VectorRecord
{
    /// <summary>
    /// Copies the caller's coordinates and metadata.
    /// </summary>
    /// <param name="id">
    /// Unique key within one collection.
    /// </param>
    /// <param name="text">
    /// Original label.
    /// </param>
    /// <param name="vector">
    /// Coordinates supplied by the collection model.
    /// </param>
    /// <param name="metadata">
    /// Case-sensitive attributes.
    /// </param>
    public VectorRecord(string id, string text, ReadOnlySpan<float> vector,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Key = new RecordId(id);
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Vector = ImmutableArray.Create(vector);
        Metadata = CopyMetadata(metadata);
    }

    /// <summary>
    /// Combines a validated record input with its resolved embedding.
    /// </summary>
    /// <param name="row">
    /// Validated record identity, text and metadata.
    /// </param>
    /// <param name="vector">
    /// Coordinates resolved for the input record.
    /// </param>
    internal VectorRecord(VectorInput row, ImmutableArray<float> vector)
    {
        ArgumentNullException.ThrowIfNull(row);
        Key = row.Id;
        Text = row.Text;
        Vector = vector;
        Metadata = row.Metadata;
    }

    /// <summary>
    /// Takes an immutable copy of the metadata after validating its keys and values.
    /// </summary>
    /// <param name="metadata">
    /// Optional record attributes keyed by name.
    /// </param>
    internal static ImmutableDictionary<string, string> CopyMetadata(IReadOnlyDictionary<string, string>? metadata)
    {
        var copy = metadata?.ToImmutableDictionary(StringComparer.Ordinal) ?? ImmutableDictionary<string, string>.Empty;
        if (copy.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null))
        {
            throw new ArgumentException("Metadata requires named attributes with string values.");
        }
        return copy;
    }

    /// <summary>
    /// Gets the document key.
    /// </summary>
    public string Id => Key.Value;

    /// <summary>
    /// Gets the validated key used for domain operations.
    /// </summary>
    public RecordId Key { get; }

    /// <summary>
    /// Gets the original label.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets stored coordinates.
    /// </summary>
    public ImmutableArray<float> Vector { get; }

    /// <summary>
    /// Gets filter attributes.
    /// </summary>
    public ImmutableDictionary<string, string> Metadata { get; }
}
