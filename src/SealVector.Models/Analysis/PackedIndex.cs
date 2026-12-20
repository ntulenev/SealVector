using System.Runtime.InteropServices;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Models.Analysis;

/// <summary>
/// Compact exhaustive index with one reusable decode buffer per search.
/// </summary>
public sealed class PackedIndex
{
    /// <summary>
    /// Encodes coordinates and retains only identifiers and packed data.
    /// </summary>
    /// <param name="rows">
    /// Source documents.
    /// </param>
    /// <param name="precision">
    /// Storage representation.
    /// </param>
    /// <param name="metric">
    /// Ranking function.
    /// </param>
    public PackedIndex(IReadOnlyList<VectorRecord> rows, Precision precision, DistanceMetric metric)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfZero(rows.Count);
        ArgumentNullException.ThrowIfNull(rows[0]);
        _precision = precision;
        _width = rows[0].Vector.Length;
        _metric = metric;
        _stride = checked(precision switch
        {
            Precision.Float32 => _width * sizeof(float),
            Precision.Half => _width * HALF_BYTES,
            Precision.Int8 => _width + sizeof(float),
            _ => throw new ArgumentOutOfRangeException(nameof(precision))
        });
        _bytes = new byte[checked(_stride * rows.Count)];
        _ids = new VectorRecord[rows.Count];
        var decoded = new float[_width];
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            ArgumentNullException.ThrowIfNull(row);
            VectorMath.Validate(row.Vector.AsSpan(), _width, metric);
            _ids[i] = new VectorRecord(row.Id, row.Text, [], row.Metadata);
            Encode(row.Vector.AsSpan(), _bytes.AsSpan(i * _stride, _stride));
            Decode(i, decoded);
            VectorMath.Validate(decoded, _width, metric);
        }
    }

    /// <summary>
    /// Gets the exact vector payload size including per-row scale factors.
    /// </summary>
    public int PayloadBytes => _bytes.Length;

    /// <summary>
    /// Searches packed rows using a full-precision query.
    /// </summary>
    /// <param name="query">
    /// Uncompressed query.
    /// </param>
    /// <param name="topK">
    /// Maximum matches.
    /// </param>
    public Hit[] Search(ReadOnlySpan<float> query, int topK)
    {
        VectorMath.Validate(query, _width, _metric);
        var heap = new TopK(new ResultLimit(topK));
        var buffer = new float[_width];
        for (var i = 0; i < _ids.Length; i++)
        {
            Decode(i, buffer);
            heap.Offer(Neighbor.Evaluate(_ids[i], query, buffer, _metric));
        }
        return heap.Drain(_metric);
    }

    private void Encode(ReadOnlySpan<float> values, Span<byte> target)
    {
        if (_precision == Precision.Float32)
        {
            MemoryMarshal.AsBytes(values).CopyTo(target);
            return;
        }
        if (_precision == Precision.Half)
        {
            var halves = MemoryMarshal.Cast<byte, Half>(target);
            for (var j = 0; j < values.Length; j++)
            {
                halves[j] = (Half)values[j];
            }
            return;
        }
        float peak = 0;
        foreach (var value in values)
        {
            peak = Math.Max(peak, Math.Abs(value));
        }
        MemoryMarshal.Write(target, in peak);
        var bytes = MemoryMarshal.Cast<byte, sbyte>(target[sizeof(float)..]);
        if (peak > 0)
        {
            for (var j = 0; j < values.Length; j++)
            {
                bytes[j] = (sbyte)Math.Round(values[j] / peak * sbyte.MaxValue);
            }
        }
    }

    private void Decode(int index, Span<float> values)
    {
        var source = _bytes.AsSpan(index * _stride, _stride);
        if (_precision == Precision.Float32)
        {
            MemoryMarshal.Cast<byte, float>(source).CopyTo(values);
            return;
        }
        if (_precision == Precision.Half)
        {
            var halves = MemoryMarshal.Cast<byte, Half>(source);
            for (var j = 0; j < values.Length; j++)
            {
                values[j] = (float)halves[j];
            }
            return;
        }
        var peak = MemoryMarshal.Read<float>(source);
        var bytes = MemoryMarshal.Cast<byte, sbyte>(source[sizeof(float)..]);
        for (var j = 0; j < values.Length; j++)
        {
            values[j] = bytes[j] / (float)sbyte.MaxValue * peak;
        }
    }

    private const int HALF_BYTES = 2;
    private readonly VectorRecord[] _ids;
    private readonly byte[] _bytes;
    private readonly Precision _precision;
    private readonly int _stride;
    private readonly int _width;
    private readonly DistanceMetric _metric;
}
