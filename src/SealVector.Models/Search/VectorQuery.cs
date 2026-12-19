using System.Collections.Immutable;

namespace SealVector;

/// <summary>
/// Validated query with a frozen filter and a single source of coordinates.
/// </summary>
public sealed class VectorQuery
{
    /// <summary>
    /// Validates search settings and freezes the caller's buffers.
    /// </summary>
    /// <param name="text">
    /// Label to embed when no vector is provided.
    /// </param>
    /// <param name="vector">
    /// Coordinates when no label is provided.
    /// </param>
    /// <param name="topK">
    /// Maximum number of results.
    /// </param>
    /// <param name="filter">
    /// Required metadata values.
    /// </param>
    /// <param name="probes">
    /// Optional IVF search width.
    /// </param>
    /// <param name="efSearch">
    /// Optional graph frontier width.
    /// </param>
    public VectorQuery(string? text, float[]? vector, int topK, IReadOnlyDictionary<string, string>? filter = null,
        int? probes = null, int? efSearch = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        if ((text is null) == (vector is null))
        {
            throw new ArgumentException("Supply exactly one of text or vector.");
        }
        if (text is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
        }
        if (probes <= 0 || efSearch <= 0)
        {
            throw new ArgumentException("Search widths must be positive.");
        }
        Text = text;
        Vector = vector?.ToImmutableArray();
        TopK = topK;
        Filter = filter?.ToImmutableDictionary(StringComparer.Ordinal);
        Probes = probes;
        EfSearch = efSearch;
    }

    /// <summary>
    /// Requests a copy of the scored vector and separate phase timings.
    /// </summary>
    public bool Explain { get; init; }

    /// <summary>
    /// Enables lexical reranking for text queries with at most 100 results.
    /// </summary>
    public bool Hybrid { get; init; }

    /// <summary>
    /// Gets the query text.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Gets the supplied coordinates.
    /// </summary>
    public ImmutableArray<float>? Vector { get; }

    /// <summary>
    /// Gets the result limit.
    /// </summary>
    public int TopK { get; }

    /// <summary>
    /// Gets the required attributes.
    /// </summary>
    public ImmutableDictionary<string, string>? Filter { get; }

    /// <summary>
    /// Gets the IVF probe count.
    /// </summary>
    public int? Probes { get; }

    /// <summary>
    /// Gets the graph frontier width.
    /// </summary>
    public int? EfSearch { get; }
}
