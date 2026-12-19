using System.Collections;
using UE4SS.Runtime;

namespace UE4SS.Objects;

public sealed unsafe class UnrealArray<T> : IReadOnlyList<T>
{
    private readonly PropertyLayout _property;
    private readonly ValueLocation _location;

    internal UnrealArray(PropertyLayout property, ValueLocation location)
    {
        _property = property;
        _location = location;
    }

    public int Count => ((RawArray*)_location.Address)->Count;

    public T this[int index]
    {
        get
        {
            var address = GetElementAddress(index);
            var element = _property.Element;
            return PropertyValue.NeedsOwner<T>(element)
                ? PropertyValue.Read<T>(element, new ValueLocation(new ElementOwner(this, index), 0))
                : PropertyValue.Read<T>(element, ValueLocation.FromAddress(address));
        }
        set => PropertyValue.Write(_property.Element, GetElementAddress(index), value);
    }

    public void Add(T value) => Insert(Count, value);

    public void Insert(int index, T value)
    {
        GameThread.VerifyAccess();
        Native.Require(Native.Api.ArrayInsert(_property.Address, _location.Address, index, 1), $"Inserting into {_property.Name}");
        try
        {
            this[index] = value;
        }
        catch
        {
            RemoveAt(index);
            throw;
        }
    }

    public void RemoveAt(int index)
    {
        GameThread.VerifyAccess();
        Native.Require(Native.Api.ArrayRemove(_property.Address, _location.Address, index, 1), $"Removing from {_property.Name}");
    }

    public void Resize(int count)
    {
        GameThread.VerifyAccess();
        Native.Require(Native.Api.ArrayResize(_property.Address, _location.Address, count), $"Resizing {_property.Name}");
    }

    public void Clear() => Resize(0);

    public T[] ToArray()
    {
        var values = new T[Count];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = this[index];
        }

        return values;
    }

    public IEnumerator<T> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private nint GetElementAddress(int index)
    {
        var array = (RawArray*)_location.Address;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, array->Count);
        return array->Data + (nint)index * _property.Element.ElementSize;
    }

    private sealed class ElementOwner(UnrealArray<T> array, int index) : IMemoryOwner
    {
        public nint Address => array.GetElementAddress(index);
    }
}

internal struct RawArray
{
    public nint Data;
    public int Count;
    public int Capacity;
}
