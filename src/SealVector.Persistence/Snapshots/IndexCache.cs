using System.Collections.Immutable;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Persistence.Snapshots;

/// <summary>
/// Encodes the optional version-one graph and partition cache in snapshot row order.
/// </summary>
internal static class IndexCache
{
    /// <summary>
    /// Writes a rebuildable index cache using the snapshot's record order.
    /// </summary>
    /// <param name="writer">
    /// Binary writer positioned at the cache section.
    /// </param>
    /// <param name="spec">
    /// Collection settings for the index.
    /// </param>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    internal static void Write(BinaryWriter writer, CollectionSpec spec, IReadOnlyList<VectorRecord> rows)
    {
        if (spec.Index == IndexType.Ivf)
        {
            var index = new IvfIndex(rows, spec.Clusters);
            foreach (var list in index.Export(rows))
            {
                foreach (var value in list.Center)
                {
                    writer.Write(value);
                }
                WritePositions(writer, list.Positions);
            }
            return;
        }

        var graph = new HnswIndex(spec, rows);
        var vertices = graph.Export(rows);
        foreach (var vertex in vertices)
        {
            writer.Write(vertex.Layers.Length - 1);
        }
        foreach (var vertex in vertices)
        {
            foreach (var layer in vertex.Layers)
            {
                WritePositions(writer, layer);
            }
        }
    }

    /// <summary>
    /// Reads the cached search structure and attaches it to the populated index.
    /// </summary>
    /// <param name="reader">
    /// Binary reader positioned at the cache section.
    /// </param>
    /// <param name="index">
    /// Index whose records have already been loaded.
    /// </param>
    internal static void Restore(BinaryReader reader, VectorIndex index)
    {
        var spec = index.Spec;
        var count = index.Count;
        if (spec.Index == IndexType.Ivf)
        {
            var lists = new InvertedList[Math.Min(spec.Clusters, count)];
            for (var i = 0; i < lists.Length; i++)
            {
                var center = ImmutableArray.CreateBuilder<float>(spec.Space.Dimensions);
                for (var j = 0; j < spec.Space.Dimensions; j++)
                {
                    center.Add(reader.ReadSingle());
                }
                lists[i] = new InvertedList(center.MoveToImmutable(), ReadPositions(reader, count));
            }
            index.RestorePartitions(lists);
        }
        else
        {
            var levels = new int[count];
            for (var i = 0; i < count; i++)
            {
                levels[i] = reader.ReadInt32();
                if (levels[i] is < 0 or > HnswIndex.LEVEL_LIMIT)
                {
                    throw new InvalidDataException("Invalid graph level.");
                }
            }
            var vertices = new VertexLinks[count];
            for (var i = 0; i < count; i++)
            {
                var layers = ImmutableArray.CreateBuilder<ImmutableArray<int>>(levels[i] + 1);
                for (var layer = 0; layer <= levels[i]; layer++)
                {
                    layers.Add(ReadPositions(reader, HnswIndex.Capacity(layer, spec.M)));
                }
                vertices[i] = new VertexLinks(layers.MoveToImmutable());
            }
            index.RestoreGraph(vertices);
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length)
        {
            throw new InvalidDataException("Unexpected trailing index data.");
        }
    }

    private static void WritePositions(BinaryWriter writer, ImmutableArray<int> positions)
    {
        writer.Write(positions.Length);
        foreach (var position in positions)
        {
            writer.Write(position);
        }
    }

    private static ImmutableArray<int> ReadPositions(BinaryReader reader, int maximum)
    {
        var count = reader.ReadInt32();
        if (count < 0 || count > maximum)
        {
            throw new InvalidDataException("Invalid neighbor or partition size.");
        }
        var result = ImmutableArray.CreateBuilder<int>(count);
        for (var i = 0; i < count; i++)
        {
            result.Add(reader.ReadInt32());
        }
        return result.MoveToImmutable();
    }
}
