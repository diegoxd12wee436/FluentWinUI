namespace FluentWinUI.Skia;

internal sealed class LruCache<TKey, TValue>(int capacity, Action<TValue>? release = null,
    IEqualityComparer<TKey>? comparer = null) where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _entries = new(comparer);
    private readonly LinkedList<(TKey Key, TValue Value)> _usage = new();

    public int Count => _entries.Count;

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
        if (_entries.Count == capacity && _usage.Last is { } last)
        {
            _usage.RemoveLast();
            _entries.Remove(last.Value.Key);
            release?.Invoke(last.Value.Value);
        }

        _entries.Add(key, _usage.AddFirst((key, value)));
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
    }
}
