using System.Collections.Immutable;

using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Shares a frozen row set across searches until a write changes the collection.
/// </summary>
internal sealed class FlatStrategy : IIndexStrategy
{
    /// <summary>
    /// Attaches the Flat strategy to the records owned by this collection.
    /// </summary>
    /// <param name="rows">
    /// Live records owned by the collection.
    /// </param>
    internal FlatStrategy(IEnumerable<VectorRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows = rows;
    }

    /// <inheritdoc/>
    public IEnumerable<VectorRecord> Candidates(ReadOnlySpan<float> query, SearchLimits limits,
        IReadOnlyDictionary<string, string>? filter)
    {
        if (_snapshot.IsDefault)
        {
            Rebuild();
        }
        return Matching(_snapshot, filter);
    }

    /// <inheritdoc/>
    public void Upsert(VectorRecord row) => _snapshot = default;

    /// <inheritdoc/>
    public void Delete(RecordId key) => _snapshot = default;

    /// <inheritdoc/>
    public void Rebuild() => _snapshot = [.. _rows];

    /// <summary>
    /// Restricts candidates to rows satisfying every requested attribute.
    /// </summary>
    /// <param name="candidates">
    /// Stable candidate records.
    /// </param>
    /// <param name="filter">
    /// Required metadata fields.
    /// </param>
    internal static IEnumerable<VectorRecord> Matching(IEnumerable<VectorRecord> candidates,
        IReadOnlyDictionary<string, string>? filter) =>
        filter is not { Count: > 0 } ? candidates
            : candidates.Where(r => filter.All(p => r.Metadata.TryGetValue(p.Key, out var value) && value == p.Value));

    private ImmutableArray<VectorRecord> _snapshot;
    private readonly IEnumerable<VectorRecord> _rows;
}
