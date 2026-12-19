using System.Collections;

namespace UE4SS.Objects;

public sealed class UnrealSet<T> : IReadOnlyCollection<T>
{
    private readonly HashContainer _container;

    internal UnrealSet(PropertyLayout property, ValueLocation location) => _container = new HashContainer(property, location);

    public int Count => _container.Count;

    public bool Contains(T value) => _container.Find(value) >= 0;

    public void Add(T value) => _container.Add(value);

    public bool Remove(T value) => _container.Remove(value);

    public void Clear() => _container.Clear();

    public IEnumerator<T> GetEnumerator() => _container.GetIndices().Select(_container.ReadKey<T>).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
