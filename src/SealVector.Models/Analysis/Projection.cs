using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Models.Analysis;

/// <summary>
/// Projects centered observations by power iteration on the implicit covariance matrix.
/// </summary>
public static class Projection
{
    /// <summary>
    /// Finds two orthogonal axes and reports coordinates in the original row order.
    /// </summary>
    /// <param name="rows">
    /// Documents with a common width.
    /// </param>
    public static MapPoint[] Pca(IReadOnlyList<VectorRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return [];
        }
        var width = rows[0].Vector.Length;
        var mean = new double[width];
        foreach (var row in rows)
        {
            VectorMath.Validate(row.Vector.AsSpan(), width, DistanceMetric.Euclidean);
            for (var i = 0; i < width; i++)
            {
                mean[i] += (double)row.Vector[i] / rows.Count;
            }
        }
        var data = rows.Select(r => r.Vector.Select((v, i) => v - mean[i]).ToArray()).ToArray();
        const int SEED = 73;
        var random = new Random(SEED);
        var first = Axis(data, new double[width], random);
        var second = Axis(data, first, random);
        return data.Select((r, i) => new MapPoint(rows[i].Id, Dot(r, first), Dot(r, second))).ToArray();
    }

    private static double[] Axis(double[][] data, double[] exclude, Random random)
    {
        const double CENTER = 0.5;
        var axis = exclude.Select(_ => random.NextDouble() - CENTER).ToArray();
        // Equal eigenvalues preserve the starting direction. Start outside the previous axis.
        Add(axis, exclude, -Dot(axis, exclude));
        var next = new double[axis.Length];
        for (var pass = 0; pass < ITERATIONS; pass++)
        {
            Array.Clear(next);
            foreach (var row in data)
            {
                Add(next, row, Dot(row, axis));
            }
            var scale = Dot(next, next);
            Add(next, exclude, -Dot(next, exclude));
            var length = Dot(next, next);
            if (length <= scale * RELATIVE_FLOOR)
            {
                return new double[axis.Length];
            }
            var norm = Math.Sqrt(length);
            for (var i = 0; i < next.Length; i++)
            {
                next[i] /= norm;
            }
            var converged = Math.Abs(Dot(axis, next) - 1) < TOLERANCE;
            (axis, next) = (next, axis);
            if (converged)
            {
                break;
            }
        }
        return axis;
    }

    private static void Add(double[] target, double[] source, double factor)
    {
        for (var i = 0; i < source.Length; i++)
        {
            target[i] += source[i] * factor;
        }
    }

    private static double Dot(double[] a, double[] b)
    {
        double product = 0;
        for (var i = 0; i < a.Length; i++)
        {
            product += a[i] * b[i];
        }
        return product;
    }

    private const int ITERATIONS = 100;
    private const double RELATIVE_FLOOR = 1e-22;
    private const double TOLERANCE = 1e-14;
}
