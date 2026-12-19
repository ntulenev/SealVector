namespace SealVector;

/// <summary>Hierarchical proximity graph. Deleted vertices remain traversable until rebuild.</summary>
internal sealed class HnswIndex
{
    internal HnswIndex(CollectionSpec spec, IEnumerable<VectorRecord> rows)
    {
        _spec = spec;
        foreach (var row in rows)
        {
            Insert(row);
        }
    }

    internal void Delete(string id)
    {
        if (_active.Remove(id, out var node))
        {
            node.Deleted = true;
        }
    }

    internal void Insert(VectorRecord row)
    {
        Delete(row.Id);
        var level = 0;
        while (level < LEVEL_LIMIT && _random.Next(_spec.M) == 0)
        {
            level++;
        }
        var node = new GraphNode(row, level);
        var start = _entry;
        _active.Add(row.Id, node);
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
                node.Links[layer].Add(neighbor);
                var reverse = neighbor.Links[layer];
                reverse.Add(node);
                if (reverse.Count > Capacity(layer))
                {
                    Prune(neighbor, reverse);
                }
                if (++count == _spec.M)
                {
                    break;
                }
            }
            if (count == 0)
            {
                // A tombstone may be the only bridge into an older component.
                node.Links[layer].Add(start);
                start.Links[layer].Add(node);
            }
            start = nearest[0];
        }
        if (level > topLevel)
        {
            _entry = node;
        }
    }

    internal IEnumerable<VectorRecord> Probe(ReadOnlySpan<float> query, int width)
    {
        var current = _entry;
        if (current is null)
        {
            return [];
        }
        for (var layer = current.Level; layer > 0; layer--)
        {
            current = Greedy(query, current, layer);
        }
        return Walk(query, current, 0, width).Where(n => !n.Deleted).Select(n => n.Row);
    }

    private GraphNode Greedy(ReadOnlySpan<float> query, GraphNode start, int layer)
    {
        var best = Evaluate(start, query);
        var current = start;
        GraphNode previous;
        do
        {
            previous = current;
            foreach (var neighbor in previous.Links[layer])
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

    private GraphNode[] Walk(ReadOnlySpan<float> query, GraphNode start, int layer, int width)
    {
        var visited = new HashSet<GraphNode> { start };
        var frontier = new PriorityQueue<GraphNode, Neighbor>(_bestFirst);
        var retained = new PriorityQueue<GraphNode, Neighbor>();
        var initial = Evaluate(start, query);
        frontier.Enqueue(start, initial);
        retained.Enqueue(start, initial);
        while (frontier.TryDequeue(out var current, out var score))
        {
            retained.TryPeek(out _, out var worst);
            if (retained.Count >= width && score.CompareTo(worst) < 0)
            {
                break;
            }
            foreach (var neighbor in current.Links[layer])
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

    private void Prune(GraphNode origin, List<GraphNode> links)
    {
        var worst = 0;
        var query = origin.Row.Vector.AsSpan();
        var minimum = Evaluate(links[0], query);
        for (var i = 1; i < links.Count; i++)
        {
            var score = Evaluate(links[i], query);
            if (score.CompareTo(minimum) < 0)
            {
                worst = i;
                minimum = score;
            }
        }
        links.RemoveAt(worst);
    }

    private int Capacity(int layer) => layer == 0 ? BASE_FACTOR * _spec.M : _spec.M;

    private Neighbor Evaluate(GraphNode node, ReadOnlySpan<float> query) =>
        Neighbor.Evaluate(node.Row, query, _spec.Metric);

    private const int LEVEL_LIMIT = 32;
    private const int BASE_FACTOR = 2;
    private const int SEED = 371;
    private static readonly IComparer<Neighbor> _bestFirst = Comparer<Neighbor>.Create((a, b) => b.CompareTo(a));
    private readonly CollectionSpec _spec;
    private readonly Random _random = new(SEED);
    private readonly Dictionary<string, GraphNode> _active = new(StringComparer.Ordinal);
    private GraphNode? _entry;
}
