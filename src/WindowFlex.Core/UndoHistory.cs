namespace WindowFlex.Core;

/// <summary>Bounded last-in, first-out history. The oldest entry is dropped when it is full. Not thread-safe.</summary>
public sealed class UndoHistory<T>(int capacity)
{
    private readonly List<T> _entries = new();
    public int Count => _entries.Count;

    public void Push(T entry)
    {
        if (_entries.Count == capacity) _entries.RemoveAt(0);
        _entries.Add(entry);
    }

    /// <summary>Takes the newest entry that is still usable; unusable ones before it (closed windows) are discarded.</summary>
    public bool TryPop(Func<T, bool> usable, out T entry)
    {
        while (_entries.Count > 0)
        {
            entry = _entries[^1];
            _entries.RemoveAt(_entries.Count - 1);
            if (usable(entry)) return true;
        }
        entry = default!;
        return false;
    }
}
