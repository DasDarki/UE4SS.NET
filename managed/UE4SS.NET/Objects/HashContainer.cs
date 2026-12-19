using UE4SS.Runtime;

namespace UE4SS.Objects;

internal sealed unsafe class HashContainer(PropertyLayout property, ValueLocation location)
{
    public PropertyLayout Property => property;

    public int Count => RequireNumber(Native.Api.ContainerCount(property.Address, location.Address));

    public IEnumerable<int> GetIndices()
    {
        for (var index = 0; index < GetCapacity(); index++)
        {
            if (GetKeyAddress(index) != 0)
            {
                yield return index;
            }
        }
    }

    public T ReadKey<T>(int index) => PropertyValue.NeedsOwner<T>(property.Element)
        ? PropertyValue.Read<T>(property.Element, new ValueLocation(new ElementOwner(this, index, false), 0))
        : PropertyValue.Read<T>(property.Element, ValueLocation.FromAddress(RequireAddress(GetKeyAddress(index))));

    public T ReadValue<T>(int index) => PropertyValue.NeedsOwner<T>(property.MapValue)
        ? PropertyValue.Read<T>(property.MapValue, new ValueLocation(new ElementOwner(this, index, true), 0))
        : PropertyValue.Read<T>(property.MapValue, ValueLocation.FromAddress(RequireAddress(GetValueAddress(index))));

    public int Find<T>(T key)
    {
        GameThread.VerifyAccess();
        var memory = CreateValue(property.Element, key);
        var index = Native.Api.ContainerFind(property.Address, location.Address, memory.Address);
        GC.KeepAlive(memory);
        return index;
    }

    public void Add<T>(T key)
    {
        GameThread.VerifyAccess();
        var memory = CreateValue(property.Element, key);
        var result = Native.Api.ContainerAdd(property.Address, location.Address, memory.Address, 0);
        GC.KeepAlive(memory);
        Native.Require(result, $"Adding to {property.Name}");
    }

    public void Add<TKey, TValue>(TKey key, TValue value)
    {
        GameThread.VerifyAccess();
        var keyMemory = CreateValue(property.Element, key);
        var valueMemory = CreateValue(property.MapValue, value);
        var result = Native.Api.ContainerAdd(property.Address, location.Address, keyMemory.Address, valueMemory.Address);
        GC.KeepAlive(keyMemory);
        GC.KeepAlive(valueMemory);
        Native.Require(result, $"Adding to {property.Name}");
    }

    public bool Remove<T>(T key)
    {
        var index = Find(key);
        return index >= 0 && Native.Api.ContainerRemove(property.Address, location.Address, index) != 0;
    }

    public void Clear()
    {
        GameThread.VerifyAccess();
        Native.Require(Native.Api.ContainerClear(property.Address, location.Address), $"Clearing {property.Name}");
    }

    private static OwnedMemory CreateValue<T>(PropertyLayout layout, T value)
    {
        var memory = OwnedMemory.Create(layout);
        PropertyValue.Write(layout, memory.Address, value);
        return memory;
    }

    private static int RequireNumber(int value) =>
        value >= 0 ? value : throw new InvalidOperationException("Reading the container failed. The UE4SS log contains the reason.");

    private static nint RequireAddress(nint address) =>
        address != 0 ? address : throw new InvalidOperationException("The container element no longer exists.");

    private int GetCapacity() => RequireNumber(Native.Api.ContainerCapacity(property.Address, location.Address));

    private nint GetKeyAddress(int index) => Native.Api.ContainerElement(property.Address, location.Address, index);

    private nint GetValueAddress(int index) => Native.Api.ContainerValue(property.Address, location.Address, index);

    private sealed class ElementOwner(HashContainer container, int index, bool isValue) : IMemoryOwner
    {
        public nint Address => RequireAddress(isValue ? container.GetValueAddress(index) : container.GetKeyAddress(index));
    }
}
