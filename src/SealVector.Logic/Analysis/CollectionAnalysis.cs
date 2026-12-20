using System.Collections.Immutable;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Models.Analysis;
using SealVector.Models.Collections;

namespace SealVector.Logic.Analysis;

/// <summary>
/// Samples collections for a bounded interactive comparison.
/// </summary>
public sealed class CollectionAnalysis : IInteractiveAnalysis
{
    /// <summary>
    /// Uses the current collection catalog.
    /// </summary>
    /// <param name="reader">
    /// Lookup by validated name.
    /// </param>
    public CollectionAnalysis(IIndexLookup reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        _reader = reader;
    }

    /// <inheritdoc/>
    public ImmutableArray<MapPoint> Project(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return [.. Projection.Pca(Capture(_reader.Open(name)))];
    }

    /// <inheritdoc/>
    public QueryProjection ProjectQuery(CollectionName name, ImmutableArray<float> query)
    {
        ArgumentNullException.ThrowIfNull(name);
        var points = ProjectQuery(_reader.Open(name), query.AsSpan());
        return new QueryProjection(points[^1], [.. points.AsSpan(0, points.Length - 1)]);
    }

    /// <inheritdoc/>
    public ImmutableArray<Measurement> Compare(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var index = _reader.Open(name);
        var rows = Capture(index);
        var queries = rows.Take(QUERY_LIMIT).Select(r => r.Vector.ToArray()).ToArray();
        return [.. Comparison.Run(index.Spec, rows, queries, TOP)];
    }

    /// <summary>
    /// Projects a read-only query alongside one consistent collection snapshot.
    /// </summary>
    /// <param name="index">
    /// Index owning the vector space.
    /// </param>
    /// <param name="query">
    /// Search coordinates to append for this calculation only.
    /// </param>
    public static MapPoint[] ProjectQuery(VectorIndex index, ReadOnlySpan<float> query)
    {
        ArgumentNullException.ThrowIfNull(index);
        index.ValidateVector(query);
        var rows = Capture(index);
        const string QUERY = "query";
        return Projection.Pca(rows.Add(new VectorRecord(QUERY, QUERY, query)));
    }

    private static ImmutableArray<VectorRecord> Capture(VectorIndex collection)
    {
        var rows = collection.Snapshot(LIMIT);
        if (rows.IsEmpty)
        {
            throw new ArgumentException($"Interactive analysis requires 1 to {LIMIT} records.");
        }
        return rows;
    }

    private const int QUERY_LIMIT = 32;
    private const int TOP = 5;
    private const int LIMIT = 2000;
    private readonly IIndexLookup _reader;
}
