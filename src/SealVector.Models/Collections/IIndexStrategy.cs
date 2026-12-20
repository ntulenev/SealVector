using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Maintains derived state and captures stable candidates while the owning index holds its lock.
/// </summary>
internal interface IIndexStrategy
{
    /// <summary>
    /// Captures rows that can be ranked after the collection lock is released.
    /// </summary>
    /// <param name="query">
    /// Coordinates to probe.
    /// </param>
    /// <param name="limits">
    /// Result and exploration budgets.
    /// </param>
    /// <param name="filter">
    /// Required metadata fields.
    /// </param>
    IEnumerable<VectorRecord> Candidates(ReadOnlySpan<float> query, SearchLimits limits,
        IReadOnlyDictionary<string, string>? filter);

    /// <summary>
    /// Incorporates a replacement or insertion.
    /// </summary>
    /// <param name="row">
    /// Validated immutable record.
    /// </param>
    void Upsert(VectorRecord row);

    /// <summary>
    /// Updates derived state after a record is removed.
    /// </summary>
    /// <param name="key">
    /// Identity of the removed record.
    /// </param>
    void Delete(RecordId key);

    /// <summary>
    /// Recreates derived state from the active records.
    /// </summary>
    void Rebuild();
}
