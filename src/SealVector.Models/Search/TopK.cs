namespace SealVector.Models.Search;

/// <summary>
/// Maintains the worst retained candidate at the root.
/// </summary>
internal sealed class TopK
{
    /// <summary>
    /// Creates a bounded heap that keeps the strongest candidates.
    /// </summary>
    /// <param name="capacity">
    /// Maximum number of candidates to retain.
    /// </param>
    internal TopK(ResultLimit capacity)
    {
        ArgumentNullException.ThrowIfNull(capacity);
        _capacity = capacity;
    }

    /// <summary>
    /// Gets the number of candidates currently retained.
    /// </summary>
    internal int Count => _heap.Count;

    /// <summary>
    /// Gets the weakest retained candidate at the root of the heap.
    /// </summary>
    internal Neighbor Worst => _heap[0];

    /// <summary>
    /// Adds a candidate if space remains or it improves the retained set.
    /// </summary>
    /// <param name="item">
    /// Scored candidate to consider.
    /// </param>
    internal void Offer(Neighbor item)
    {
        if (Count < _capacity.Value)
        {
            var position = Count;
            _heap.Add(item);
            while (position > 0)
            {
                var parent = (position - 1) / CHILDREN;
                if (_heap[parent].CompareTo(item) <= 0)
                {
                    break;
                }
                _heap[position] = _heap[parent];
                position = parent;
            }
            _heap[position] = item;
        }
        else if (item.CompareTo(Worst) > 0)
        {
            Sink(item);
        }
    }

    /// <summary>
    /// Removes all candidates and returns their hits from best to worst.
    /// </summary>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal Hit[] Drain(DistanceMetric metric)
    {
        var result = new Hit[Count];
        while (Count > 0)
        {
            result[Count - 1] = Worst.ToHit(metric);
            var last = _heap[^1];
            _heap.RemoveAt(Count - 1);
            if (Count != 0)
            {
                Sink(last);
            }
        }
        return result;
    }

    private void Sink(Neighbor item)
    {
        var position = 0;
        while (position < Count / CHILDREN)
        {
            var child = position * CHILDREN + 1;
            if (child + 1 < Count && _heap[child + 1].CompareTo(_heap[child]) < 0)
            {
                child++;
            }
            if (_heap[child].CompareTo(item) >= 0)
            {
                break;
            }
            _heap[position] = _heap[child];
            position = child;
        }
        _heap[position] = item;
    }

    private const int CHILDREN = 2;
    private readonly ResultLimit _capacity;
    private readonly List<Neighbor> _heap = [];
}
