using System.Runtime.InteropServices;

namespace SealVector;

/// <summary>
/// One graph vertex with independent adjacency lists for each layer.
/// </summary>
internal sealed class GraphNode
{
    internal GraphNode(VectorRecord row, int level)
    {
        ArgumentNullException.ThrowIfNull(row);
        Row = row;
        _links = Enumerable.Range(0, level + 1).Select(_ => new List<GraphNode>()).ToArray();
    }

    internal VectorRecord Row { get; }
    internal int Level => _links.Length - 1;
    internal bool Deleted { get; set; }

    // Valid only until the next mutation of this layer under the collection lock.
    internal ReadOnlySpan<GraphNode> Neighbors(int layer) => CollectionsMarshal.AsSpan(_links[layer]);

    internal void Connect(int layer, GraphNode target) => _links[layer].Add(target);

    internal void Join(int layer, GraphNode neighbor)
    {
        var outgoing = _links[layer];
        var incoming = neighbor._links[layer];
        if (layer == 0 && outgoing.Count == 0)
        {
            // Splice this vertex into the directed cycle in slot zero before pruning reverse links.
            if (incoming.Count > 0)
            {
                outgoing.Add(incoming[0]);
            }
            incoming.Insert(0, this);
        }
        else
        {
            incoming.Add(this);
        }
        if (!outgoing.Contains(neighbor))
        {
            outgoing.Add(neighbor);
        }
    }

    internal void Disconnect(int layer, int index) => _links[layer].RemoveAt(index);

    private readonly List<GraphNode>[] _links;
}
