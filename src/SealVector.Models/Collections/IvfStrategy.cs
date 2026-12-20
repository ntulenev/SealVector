using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Replaces immutable partitions on demand after collection changes.
/// </summary>
internal sealed class IvfStrategy : IIndexStrategy
{
    /// <summary>
    /// Attaches the Ivf strategy to the records owned by this collection.
    /// </summary>
    /// <param name="rows">
    /// Live records used for training.
    /// </param>
    /// <param name="clusters">
    /// Maximum number of lists.
    /// </param>
    /// <param name="probes">
    /// Default query probe count.
    /// </param>
    /// <param name="restored">
    /// Previously validated snapshot partitions.
    /// </param>
    internal IvfStrategy(IEnumerable<VectorRecord> rows, int clusters, ProbeCount probes,
        IvfIndex? restored = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(probes);
        _rows = rows;
        _clusters = clusters;
        _probes = probes;
        _partitions = restored;
    }

    /// <inheritdoc/>
    public IEnumerable<VectorRecord> Candidates(ReadOnlySpan<float> query, SearchLimits limits,
        IReadOnlyDictionary<string, string>? filter)
    {
        ArgumentNullException.ThrowIfNull(limits);
        return FlatStrategy.Matching(Partitions.Probe(query, limits.Probes ?? _probes), filter);
    }

    /// <inheritdoc/>
    public void Upsert(VectorRecord row) => _partitions = null;

    /// <inheritdoc/>
    public void Delete(RecordId key) => _partitions = null;

    /// <inheritdoc/>
    public void Rebuild() => _partitions = new IvfIndex(_rows, _clusters);

    /// <summary>
    /// Returns the number of records in each list.
    /// </summary>
    internal int[] Sizes() => Partitions.Sizes;

    private IvfIndex Partitions => _partitions ??= new IvfIndex(_rows, _clusters);
    private IvfIndex? _partitions;
    private readonly IEnumerable<VectorRecord> _rows;
    private readonly int _clusters;
    private readonly ProbeCount _probes;
}
