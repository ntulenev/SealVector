namespace SealVector;

/// <summary>Deterministic Lloyd clustering followed by inverted lists of original documents.</summary>
internal sealed class IvfIndex
{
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

    internal IvfIndex(CollectionSpec spec, IReadOnlyList<VectorRecord> rows, BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(reader);
        var count = Math.Min(spec.Clusters, rows.Count);
        _centers = new float[count][];
        _lists = new List<VectorRecord>[count];
        var seen = new HashSet<int>();
        for (var i = 0; i < count; i++)
        {
            _centers[i] = Enumerable.Range(0, spec.Space.Dimensions).Select(_ => reader.ReadSingle()).ToArray();
            _lists[i] = [];
            var size = reader.ReadInt32();
            if (size < 0 || size > rows.Count || !_centers[i].All(float.IsFinite))
            {
                throw new InvalidDataException("Invalid partition.");
            }
            for (var j = 0; j < size; j++)
            {
                var position = reader.ReadInt32();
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

    internal void Write(BinaryWriter writer, IReadOnlyList<VectorRecord> rows)
    {
        var positions = rows.Select((r, i) => (r.Id, i)).ToDictionary();
        for (var c = 0; c < _centers.Length; c++)
        {
            foreach (var coordinate in _centers[c])
            {
                writer.Write(coordinate);
            }
            writer.Write(_lists[c].Count);
            foreach (var row in _lists[c])
            {
                writer.Write(positions[row.Id]);
            }
        }
    }

    internal int[] Sizes => _lists.Select(items => items.Count).ToArray();

    internal IEnumerable<VectorRecord> Probe(ReadOnlySpan<float> query, int nprobe)
    {
        var scores = new (double Distance, int Index)[_centers.Length];
        for (var c = 0; c < scores.Length; c++)
        {
            scores[c] = (Distance(query, _centers[c]), c);
        }
        Array.Sort(scores);
        return scores.Take(nprobe).SelectMany(pair => _lists[pair.Index]);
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
