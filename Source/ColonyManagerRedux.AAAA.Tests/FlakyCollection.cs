// FlakyCollection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.AAAA.Tests;

/// <summary>
/// An <see cref="ICollection{T}"/> over <paramref name="items"/> whose <see cref="Add"/> throws
/// once it holds <paramref name="failAfter"/> items, to simulate a collection swap failing part
/// way through. With <paramref name="failOnce"/>, only the first such <see cref="Add"/> throws.
/// </summary>
internal sealed class FlakyCollection<T>(List<T> items, int failAfter, bool failOnce = false)
    : ICollection<T>
{
    private bool _hasFailed;

    public int Count => items.Count;
    public bool IsReadOnly => false;

    public void Add(T item)
    {
        if (items.Count >= failAfter && !(failOnce && _hasFailed))
        {
            _hasFailed = true;
            throw new InvalidOperationException("Simulated failure");
        }
        items.Add(item);
    }

    public void Clear() => items.Clear();

    public bool Contains(T item) => items.Contains(item);

    public void CopyTo(T[] array, int arrayIndex) => items.CopyTo(array, arrayIndex);

    public bool Remove(T item) => items.Remove(item);

    public IEnumerator<T> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
