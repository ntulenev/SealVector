namespace SealVector;

/// <summary>One graph vertex with independent adjacency lists for each layer.</summary>
internal sealed class GraphNode
{
    internal GraphNode(VectorRecord row, int level)
    {
        Row = row;
        Links = Enumerable.Range(0, level + 1).Select(_ => new List<GraphNode>()).ToArray();
    }

    internal VectorRecord Row { get; }
    internal List<GraphNode>[] Links { get; }
    internal int Level => Links.Length - 1;
    internal bool Deleted { get; set; }
}
