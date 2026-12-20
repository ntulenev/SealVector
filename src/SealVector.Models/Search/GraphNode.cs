using System.Runtime.InteropServices;

using SealVector.Models.Collections;

namespace SealVector.Models.Search;

/// <summary>
/// One graph vertex with independent adjacency lists for each layer.
/// </summary>
internal sealed class GraphNode
{
    /// <summary>
    /// Allocates neighbor lists from the base layer through the assigned graph level.
    /// </summary>
    /// <param name="row">
    /// Record represented by this graph vertex.
    /// </param>
    /// <param name="level">
    /// Highest layer to allocate, including layer zero.
    /// </param>
    internal GraphNode(VectorRecord row, int level)
    {
        ArgumentNullException.ThrowIfNull(row);
        Row = row;
        _links = Enumerable.Range(0, level + 1).Select(_ => new List<GraphNode>()).ToArray();
    }

    /// <summary>
    /// Gets the indexed record represented by this vertex.
    /// </summary>
    internal VectorRecord Row { get; }

    /// <summary>
    /// Gets the highest layer containing this vertex.
    /// </summary>
    internal int Level => _links.Length - 1;

    /// <summary>
    /// Gets or sets whether to skip this vertex when returning live records.
    /// </summary>
    internal bool Deleted { get; set; }

    /// <summary>
    /// Borrows the links for one layer until its next mutation under the collection lock.
    /// </summary>
    /// <param name="layer">
    /// Zero-based graph layer.
    /// </param>
    internal ReadOnlySpan<GraphNode> Neighbors(int layer) => CollectionsMarshal.AsSpan(_links[layer]);

    /// <summary>
    /// Adds a directed edge to a restored layer.
    /// </summary>
    /// <param name="layer">
    /// Zero-based graph layer.
    /// </param>
    /// <param name="target">
    /// Vertex at the other end of the edge.
    /// </param>
    internal void Connect(int layer, GraphNode target) => _links[layer].Add(target);

    /// <summary>
    /// Links both vertices and preserves the directed cycle on the base layer.
    /// </summary>
    /// <param name="layer">
    /// Zero-based graph layer.
    /// </param>
    /// <param name="neighbor">
    /// Vertex to link to this node.
    /// </param>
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

    /// <summary>
    /// Removes the link at the given position during neighbor pruning.
    /// </summary>
    /// <param name="layer">
    /// Zero-based graph layer.
    /// </param>
    /// <param name="index">
    /// Zero-based position in the neighbor list.
    /// </param>
    internal void Disconnect(int layer, int index) => _links[layer].RemoveAt(index);

    private readonly List<GraphNode>[] _links;
}
