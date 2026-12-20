using SealVector.Models.Collections;

namespace SealVector.Models.Search;

/// <summary>
/// Deterministic Lloyd clustering followed by inverted lists of original documents.
/// </summary>
internal sealed class IvfIndex
{
    /// <summary>
    /// Trains centroids and assigns each input record to an inverted list.
    /// </summary>
    /// <param name="source">
    /// Training records used to compute centroids and membership.
    /// </param>
    /// <param name="clusters">
    /// Requested number of inverted lists.
    /// </param>
    internal IvfIndex(IEnumerable<VectorRecord> source, int clusters)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = source.ToArray();
        var count = Math.Min(clusters, rows.Length);
        _centers = new float[count][];
        _lists = new List<VectorRecord>[count];
        if (count == 0)
        {
            return;
        }

        // Evenly spaced seeds avoid choosing the first block of a sorted input.
        for (var c = 0; c < count; c++)
        {
            _centers[c] = rows[(int)((long)c * (rows.Length - 1) / Math.Max(1, count - 1))].Vector.ToArray();
            _lists[c] = [];
        }
        var previous = Enumerable.Repeat(-1, rows.Length).ToArray();
        for (var iteration = 0; iteration < MAX_PASSES; iteration++)
        {
            foreach (var list in _lists)
            {
                list.Clear();
            }
            var changed = false;
            for (var i = 0; i < rows.Length; i++)
            {
                var cluster = Nearest(rows[i].Vector.AsSpan());
                changed |= previous[i] != cluster;
                previous[i] = cluster;
                _lists[cluster].Add(rows[i]);
            }
            if (!changed)
            {
                break;
            }
            UpdateCenters();
        }
    }

    /// <summary>
    /// Reconstructs centroids and list memberships from saved partitions.
    /// </summary>
    /// <param name="spec">
    /// Collection settings for the index.
    /// </param>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    /// <param name="partitions">
    /// Stored centroids and record memberships.
    /// </param>
    internal IvfIndex(CollectionSpec spec, IReadOnlyList<VectorRecord> rows,
        IReadOnlyList<InvertedList> partitions)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(partitions);
        if (partitions.Count != Math.Min(spec.Clusters, rows.Count))
        {
            throw new InvalidDataException("Unexpected partition count.");
        }
        var count = Math.Min(spec.Clusters, rows.Count);
        _centers = new float[count][];
        _lists = new List<VectorRecord>[count];
        var seen = new HashSet<int>();
        for (var i = 0; i < count; i++)
        {
            var partition = partitions[i];
            _centers[i] = partition.Center.ToArray();
            _lists[i] = [];
            if (_centers[i].Length != spec.Space.Dimensions || !_centers[i].All(float.IsFinite))
            {
                throw new InvalidDataException("Invalid partition.");
            }
            foreach (var position in partition.Positions)
            {
                if ((uint)position >= rows.Count || !seen.Add(position))
                {
                    throw new InvalidDataException("Invalid inverted list.");
                }
                _lists[i].Add(rows[position]);
            }
        }
        if (seen.Count != rows.Count)
        {
            throw new InvalidDataException("Incomplete partitions.");
        }
    }

    /// <summary>
    /// Encodes the centroid and record positions of each inverted list.
    /// </summary>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    internal IEnumerable<InvertedList> Export(IReadOnlyList<VectorRecord> rows)
    {
        var positions = rows.Select((row, i) => (row.Key, i)).ToDictionary();
        for (var i = 0; i < _centers.Length; i++)
        {
            yield return new InvertedList([.. _centers[i]], [.. _lists[i].Select(row => positions[row.Key])]);
        }
    }

    /// <summary>
    /// Gets the current record count of each inverted list in centroid order.
    /// </summary>
    internal int[] Sizes => _lists.Select(items => items.Count).ToArray();

    /// <summary>
    /// Returns records from the nearest populated inverted lists.
    /// </summary>
    /// <param name="query">
    /// Query coordinates in the collection vector space.
    /// </param>
    /// <param name="nprobe">
    /// Maximum number of populated lists to visit.
    /// </param>
    internal IEnumerable<VectorRecord> Probe(ReadOnlySpan<float> query, ProbeCount nprobe)
    {
        var scores = new (double Distance, int Index)[_centers.Length];
        var populated = 0;
        for (var c = 0; c < scores.Length; c++)
        {
            if (_lists[c].Count > 0)
            {
                scores[populated++] = (Distance(query, _centers[c]), c);
            }
        }
        Array.Sort(scores, 0, populated);
        return scores.Take(Math.Min(nprobe.Value, populated)).SelectMany(pair => _lists[pair.Index]);
    }

    private int Nearest(ReadOnlySpan<float> row)
    {
        var index = 0;
        var best = double.PositiveInfinity;
        for (var c = 0; c < _centers.Length; c++)
        {
            var distance = Distance(row, _centers[c]);
            if (distance < best)
            {
                best = distance;
                index = c;
            }
        }
        return index;
    }

    private void UpdateCenters()
    {
        var sums = new double[_centers[0].Length];
        for (var c = 0; c < _centers.Length; c++)
        {
            var list = _lists[c];
            if (list.Count == 0)
            {
                continue;
            }
            Array.Clear(sums);
            foreach (var row in list)
            {
                for (var j = 0; j < sums.Length; j++)
                {
                    sums[j] += row.Vector[j];
                }
            }
            for (var j = 0; j < sums.Length; j++)
            {
                _centers[c][j] = (float)(sums[j] / list.Count);
            }
        }
    }

    private static double Distance(ReadOnlySpan<float> a, float[] b) =>
        SimdMath.Measure(a, b, DistanceMetric.Euclidean);

    private const int MAX_PASSES = 24;
    private readonly float[][] _centers;
    private readonly List<VectorRecord>[] _lists;
}
