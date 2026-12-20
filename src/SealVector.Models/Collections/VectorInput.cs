using System.Collections.Immutable;

namespace SealVector.Models.Collections;

/// <summary>
/// One immutable input to a mixed text and vector import.
/// </summary>
public sealed class VectorInput
{
    /// <summary>
    /// Snapshots the document before asynchronous work begins.
    /// </summary>
    /// <param name="id">
    /// Validated document key.
    /// </param>
    /// <param name="text">
    /// Source label, required when coordinates are missing.
    /// </param>
    /// <param name="metadata">
    /// Document attributes.
    /// </param>
    /// <param name="vector">
    /// Coordinates or null to request an embedding.
    /// </param>
    public VectorInput(RecordId id, string text, IReadOnlyDictionary<string, string>? metadata = null,
        float[]? vector = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(text);
        if (vector is null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
        }
        Id = id;
        Text = text;
        Metadata = VectorRecord.CopyMetadata(metadata);
        Vector = vector?.ToImmutableArray();
    }

    /// <summary>
    /// Creates a record using supplied coordinates or a copy of the generated vector.
    /// </summary>
    /// <param name="generated">
    /// Fallback coordinates for a text-only input.
    /// </param>
    public VectorRecord Materialize(ReadOnlySpan<float> generated = default)
    {
        if (Vector is null && generated.IsEmpty)
        {
            throw new ArgumentException("Text-only input requires generated coordinates.", nameof(generated));
        }
        return new VectorRecord(this, Vector ?? ImmutableArray.Create(generated));
    }

    /// <summary>
    /// Gets the target key.
    /// </summary>
    public RecordId Id { get; }

    /// <summary>
    /// Gets the original label.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the immutable attributes.
    /// </summary>
    public ImmutableDictionary<string, string> Metadata { get; }

    /// <summary>
    /// Gets supplied coordinates or null for a pending embedding.
    /// </summary>
    public ImmutableArray<float>? Vector { get; }
}
