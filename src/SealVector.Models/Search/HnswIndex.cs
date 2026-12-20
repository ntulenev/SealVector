using System.Collections.Immutable;

using SealVector.Models.Collections;

namespace SealVector.Models.Search;

/// <summary>
/// Hierarchical proximity graph. Deleted vertices remain traversable until rebuild.
/// </summary>
internal sealed class HnswIndex
{
    /// <summary>
    /// Builds a graph by inserting records in enumeration order.
    /// </summary>
    /// <param name="spec">
    /// Collection settings for the index.
    /// </param>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    /// <param name="seed">
    /// Seed for deterministic assignment of graph levels.
    /// </param>
    internal HnswIndex(CollectionSpec spec, IEnumerable<VectorRecord> rows, int seed = SEED)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        _spec = spec;
        _random = new Random(seed);
        foreach (var row in rows)
        {
            Insert(row);
        }
    }

    /// <summary>
    /// Reconstructs graph layers and edges from stored vertex positions.
    /// </summary>
    /// <param name="spec">
    /// Collection settings for the index.
    /// </param>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    /// <param name="vertices">
    /// Saved graph levels and links in snapshot order.
    /// </param>
    /// <param name="seed">
    /// Seed for deterministic assignment of graph levels.
    /// </param>
    internal HnswIndex(CollectionSpec spec, IReadOnlyList<VectorRecord> rows,
        IReadOnlyList<VertexLinks> vertices, int seed = SEED)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        _spec = spec;
        _random = new Random(seed);
        ArgumentNullException.ThrowIfNull(vertices);
        if (vertices.Count != rows.Count)
        {
            throw new InvalidDataException("Mismatched graph vertex count.");
        }
        var nodes = new GraphNode[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            var level = vertices[i].Layers.Length - 1;
            if (level != NextLevel())
            {
                throw new InvalidDataException("Unexpected graph level.");
            }
            nodes[i] = new GraphNode(rows[i], level);
            _active.Add(rows[i].Key, nodes[i]);
            if (_entry is null || _entry.Level < level)
            {
                _entry = nodes[i];
            }
        }
        var targets = new HashSet<int>();
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            for (var layer = 0; layer <= node.Level; layer++)
            {
                var links = vertices[i].Layers[layer];
                if (links.Length > Capacity(layer, spec.M) || (layer == 0 && nodes.Length > 1 && links.IsEmpty))
                {
                    throw new InvalidDataException("Invalid graph degree.");
                }
                targets.Clear();
                foreach (var position in links)
                {
                    if ((uint)position >= nodes.Length || nodes[position].Level < layer || nodes[position] == node
                        || !targets.Add(position))
                    {
                        throw new InvalidDataException("Invalid graph edge.");
                    }
                    node.Connect(layer, nodes[position]);
                }
            }
        }
    }

    /// <summary>
    /// Encodes live graph links as positions in the supplied snapshot order.
    /// </summary>
    /// <param name="rows">
    /// Records in snapshot order.
    /// </param>
    internal ImmutableArray<VertexLinks> Export(IReadOnlyList<VectorRecord> rows)
    {
        var nodes = rows.Select(r => _active[r.Key]).ToArray();
        var positions = nodes.Select((n, i) => (n, i)).ToDictionary();
        var vertices = ImmutableArray.CreateBuilder<VertexLinks>(rows.Count);
        foreach (var node in nodes)
        {
            var layers = ImmutableArray.CreateBuilder<ImmutableArray<int>>(node.Level + 1);
            for (var layer = 0; layer <= node.Level; layer++)
            {
                var links = node.Neighbors(layer);
                var targets = ImmutableArray.CreateBuilder<int>(links.Length);
                foreach (var adjacent in links)
                {
                    targets.Add(positions[adjacent]);
                }
                layers.Add(targets.MoveToImmutable());
            }
            vertices.Add(new VertexLinks(layers.MoveToImmutable()));
        }
        return vertices.MoveToImmutable();
    }

    /// <summary>
    /// Marks the active vertex as deleted while keeping its links available for traversal.
    /// </summary>
    /// <param name="id">
    /// Key of the record to retire.
    /// </param>
    internal void Delete(RecordId id)
    {
        if (_active.Remove(id, out var node))
        {
            node.Deleted = true;
        }
    }

    /// <summary>
    /// Replaces any active record with the same key and connects a fresh vertex.
    /// </summary>
    /// <param name="row">
    /// Record whose vector determines its neighbors.
    /// </param>
    internal void Insert(VectorRecord row)
    {
        Delete(row.Key);
        var level = NextLevel();
        var node = new GraphNode(row, level);
        Link(row, node, level);
    }

    private int NextLevel()
    {
        var level = 0;
        while (level < LEVEL_LIMIT && _random.Next(_spec.M) == 0)
        {
            level++;
        }
        return level;
    }

    private void Link(VectorRecord row, GraphNode node, int level)
    {
        var start = _entry;
        _active.Add(row.Key, node);
        if (start is null)
        {
            _entry = node;
            return;
        }
        var topLevel = start.Level;
        var query = row.Vector.AsSpan();
        for (var layer = start.Level; layer > level; layer--)
        {
            start = Greedy(query, start, layer);
        }
        for (var layer = Math.Min(level, start.Level); layer >= 0; layer--)
        {
            var nearest = Walk(query, start, layer, _spec.EfConstruction);
            var count = 0;
            foreach (var neighbor in nearest)
            {
                if (neighbor.Deleted)
                {
                    continue;
                }
                Join(node, layer, neighbor);
                if (++count == _spec.M)
                {
                    break;
                }
            }
            if (count == 0)
            {
                // A tombstone may be the only bridge into an older component.
                Join(node, layer, start);
            }
            start = nearest[0];
        }
        if (level > topLevel)
        {
            _entry = node;
        }
    }

    /// <summary>
    /// Descends the graph and searches the base layer for live candidate records.
    /// </summary>
    /// <param name="query">
    /// Query coordinates in the collection vector space.
    /// </param>
    /// <param name="width">
    /// Size of the candidate set retained during graph search.
    /// </param>
    internal IEnumerable<VectorRecord> Probe(ReadOnlySpan<float> query, SearchWidth width)
    {
        var current = _entry;
        if (current is null || _active.Count == 0)
        {
            return [];
        }
        for (var layer = current.Level; layer > 0; layer--)
        {
            current = Greedy(query, current, layer);
        }
        var results = Walk(query, current, 0, width.Value, liveOnly: true);
        return results.Select(n => n.Row);
    }

    private GraphNode Greedy(ReadOnlySpan<float> query, GraphNode start, int layer)
    {
        var best = Evaluate(start, query);
        var current = start;
        GraphNode previous;
        do
        {
            previous = current;
            foreach (var neighbor in previous.Neighbors(layer))
            {
                var score = Evaluate(neighbor, query);
                if (score.CompareTo(best) > 0)
                {
                    best = score;
                    current = neighbor;
                }
            }
        }
        while (previous != current);
        return current;
    }

    private GraphNode[] Walk(ReadOnlySpan<float> query, GraphNode start, int layer, int width,
        bool liveOnly = false)
    {
        var visited = new HashSet<GraphNode> { start };
        var frontier = new PriorityQueue<GraphNode, Neighbor>(_bestFirst);
        var retained = new PriorityQueue<GraphNode, Neighbor>();
        var initial = Evaluate(start, query);
        frontier.Enqueue(start, initial);
        if (!liveOnly || !start.Deleted)
        {
            retained.Enqueue(start, initial);
        }
        while (frontier.TryDequeue(out var current, out var score))
        {
            retained.TryPeek(out _, out var worst);
            if (retained.Count >= width && score.CompareTo(worst) < 0)
            {
                break;
            }
            foreach (var neighbor in current.Neighbors(layer))
            {
                if (!visited.Add(neighbor))
                {
                    continue;
                }
                var candidate = Evaluate(neighbor, query);
                retained.TryPeek(out _, out worst);
                if (retained.Count < width || candidate.CompareTo(worst) > 0)
                {
                    frontier.Enqueue(neighbor, candidate);
                    if (liveOnly && neighbor.Deleted)
                    {
                        continue;
                    }
                    retained.Enqueue(neighbor, candidate);
                    if (retained.Count > width)
                    {
                        retained.Dequeue();
                    }
                }
            }
        }
        var ordered = new GraphNode[retained.Count];
        while (retained.Count > 0)
        {
            ordered[retained.Count - 1] = retained.Dequeue();
        }
        return ordered;
    }

    private void Join(GraphNode node, int layer, GraphNode neighbor)
    {
        node.Join(layer, neighbor);
        if (neighbor.Neighbors(layer).Length > Capacity(layer, _spec.M))
        {
            Prune(neighbor, layer);
        }
    }

    private void Prune(GraphNode origin, int layer)
    {
        var links = origin.Neighbors(layer);
        // The base layer reserves its first edge for reachability, including through tombstones.
        var worst = layer == 0 ? 1 : 0;
        var query = origin.Row.Vector.AsSpan();
        var minimum = Evaluate(links[worst], query);
        for (var i = worst + 1; i < links.Length; i++)
        {
            var score = Evaluate(links[i], query);
            if (score.CompareTo(minimum) < 0)
            {
                worst = i;
                minimum = score;
            }
        }
        origin.Disconnect(layer, worst);
    }

    /// <summary>
    /// Returns the neighbor limit for a layer, allowing extra links at the base.
    /// </summary>
    /// <param name="layer">
    /// Zero-based graph layer.
    /// </param>
    /// <param name="degree">
    /// Configured upper-layer degree limit.
    /// </param>
    internal static int Capacity(int layer, int degree) => layer == 0 ? BASE_FACTOR * degree : degree;

    private Neighbor Evaluate(GraphNode node, ReadOnlySpan<float> query) =>
        Neighbor.Evaluate(node.Row, query, _spec.Metric);

    /// <summary>
    /// Limits the highest level that can be assigned to a graph vertex.
    /// </summary>
    internal const int LEVEL_LIMIT = 32;
    private const int BASE_FACTOR = 2;
    // Both v1 cache construction and restoration must start with the same sequence.
    private const int SEED = 371;
    private static readonly IComparer<Neighbor> _bestFirst = Comparer<Neighbor>.Create((a, b) => b.CompareTo(a));
    private readonly CollectionSpec _spec;
    private readonly Random _random;
    private readonly Dictionary<RecordId, GraphNode> _active = [];
    private GraphNode? _entry;
}
