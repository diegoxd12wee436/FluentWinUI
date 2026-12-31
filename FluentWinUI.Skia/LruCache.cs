namespace FluentWinUI.Skia;

internal sealed class LruCache<TKey, TValue>(int capacity, Action<TValue>? release = null,
    IEqualityComparer<TKey>? comparer = null, long maxWeight = long.MaxValue,
    Func<TValue, long>? getWeight = null) where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value, long Weight)>> _entries = new(comparer);
    private readonly LinkedList<(TKey Key, TValue Value, long Weight)> _usage = new();
    private long _weight;

    public int Count => _entries.Count;
    public long Weight => _weight;

    public bool TryGetValue(TKey key, out TValue value)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            value = default!;
            return false;
        }

        if (_usage.First != entry)
        {
            _usage.Remove(entry);
            _usage.AddFirst(entry);
        }

        value = entry.Value.Value;
        return true;
    }

    public void Add(TKey key, TValue value)
    {
        long weight = getWeight?.Invoke(value) ?? 0;
        if (weight < 0 || weight > maxWeight)
            throw new ArgumentOutOfRangeException(nameof(value));

        var entry = _usage.Last;
        while ((_entries.Count >= capacity || weight > maxWeight - _weight) && _usage.Last is { } last)
        {
            _usage.RemoveLast();
            _entries.Remove(last.Value.Key);
            _weight -= last.Value.Weight;
            release?.Invoke(last.Value.Value);
        }

        var item = (key, value, weight);
        if (entry is { List: null })
            entry.Value = item;
        else
            entry = new(item);
        _entries.Add(key, entry);
        _usage.AddFirst(entry);
        _weight += weight;
    }

    public void RemoveWhere(Predicate<TKey> match)
    {
        for (var entry = _usage.First; entry != null;)
        {
            var next = entry.Next;
            if (match(entry.Value.Key))
            {
                _entries.Remove(entry.Value.Key);
                _usage.Remove(entry);
                _weight -= entry.Value.Weight;
                release?.Invoke(entry.Value.Value);
            }
            entry = next;
        }
    }

    public void Clear()
    {
        if (release is not null)
        {
            foreach (var entry in _usage)
                release(entry.Value);
        }

        _usage.Clear();
        _entries.Clear();
        _weight = 0;
    }
}
