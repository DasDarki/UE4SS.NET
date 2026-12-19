using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace UE4SS.Objects;

public sealed class UnrealMap<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
{
    private readonly HashContainer _container;

    internal UnrealMap(PropertyLayout property, ValueLocation location) => _container = new HashContainer(property, location);

    public int Count => _container.Count;

    public IEnumerable<TKey> Keys => _container.GetIndices().Select(_container.ReadKey<TKey>);

    public IEnumerable<TValue> Values => _container.GetIndices().Select(_container.ReadValue<TValue>);

    public TValue this[TKey key]
    {
        get => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"{_container.Property.Name} has no key {key}.");
        set => _container.Add(key, value);
    }

    public bool ContainsKey(TKey key) => _container.Find(key) >= 0;

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        var index = _container.Find(key);
        value = index >= 0 ? _container.ReadValue<TValue>(index) : default;
        return index >= 0;
    }

    public bool Remove(TKey key) => _container.Remove(key);

    public void Clear() => _container.Clear();

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _container.GetIndices()
        .Select(index => KeyValuePair.Create(_container.ReadKey<TKey>(index), _container.ReadValue<TValue>(index)))
        .GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
