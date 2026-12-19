namespace SealVector;

/// <summary>
/// Maintains the worst retained candidate at the root.
/// </summary>
internal sealed class TopK
{
    internal TopK(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _capacity = capacity;
    }

    internal int Count => _heap.Count;
    internal Neighbor Worst => _heap[0];

    internal void Offer(Neighbor item)
    {
        if (Count < _capacity)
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
    private readonly int _capacity;
    private readonly List<Neighbor> _heap = [];
}
