using UE4SS.Runtime;

namespace UE4SS.Objects;

public unsafe class UnrealStruct(StructLocation location) : IMemoryOwner
{
    nint IMemoryOwner.Address => Address;

    public string StructPath => Native.GetString(StringKind.ObjectPath, location.Structure.Resolve());

    internal ObjectHandle Structure => location.Structure;

    internal nint Address => location.Value.Address;

    public static UnrealStruct New(string structPath) => new(Allocate(structPath));

    public static T New<T>() where T : UnrealStruct, IUnrealStruct<T> => T.Create(Allocate(T.StructPath));

    public T Get<T>(string propertyName, int index = 0)
    {
        var property = PropertyCache.Get(location.Structure.Resolve(), propertyName);
        return PropertyValue.Read<T>(property, new ValueLocation(this, property.GetOffset(index)));
    }

    public void Set<T>(string propertyName, T value, int index = 0)
    {
        var property = PropertyCache.Get(location.Structure.Resolve(), propertyName);
        PropertyValue.Write(property, Address + property.GetOffset(index), value);
    }

    public string ExportText(string propertyName)
    {
        var property = PropertyCache.Get(location.Structure.Resolve(), propertyName);
        return Native.ExportText(property.Address, Address + property.Offset);
    }

    public void ImportText(string propertyName, string text)
    {
        GameThread.VerifyAccess();
        var property = PropertyCache.Get(location.Structure.Resolve(), propertyName);
        Native.ImportText(property.Address, Address + property.Offset, text);
    }

    public UnrealStruct Copy() => new(CopyMemory());

    public T CopyAs<T>() where T : UnrealStruct, IUnrealStruct<T>
    {
        var expected = Native.FindObject(T.StructPath);
        for (var structure = location.Structure.Resolve(); structure != 0; structure = Native.Api.GetSuper(structure))
        {
            if (structure == expected)
            {
                return T.Create(CopyMemory());
            }
        }

        throw new InvalidCastException($"{StructPath} is not a {T.StructPath}.");
    }

    internal void CopyTo(PropertyLayout property, nint destination)
    {
        if (property.Structure != location.Structure)
        {
            throw new InvalidCastException($"{property.Name} cannot store a {StructPath}.");
        }

        Native.Require(Native.Api.CopyStructure(location.Structure.Resolve(), destination, Address), $"Copying {StructPath}");
    }

    private static StructLocation Allocate(string structPath)
    {
        GameThread.VerifyAccess();
        var structure = Native.FindObject(structPath);
        if (structure == 0)
        {
            throw new InvalidOperationException($"{structPath} is not loaded.");
        }

        var handle = Native.Api.GetHandle(structure);
        return new StructLocation(new ValueLocation(OwnedMemory.CreateStructure(handle), 0), handle);
    }

    private StructLocation CopyMemory()
    {
        GameThread.VerifyAccess();
        var memory = OwnedMemory.CreateStructure(location.Structure);
        Native.Require(Native.Api.CopyStructure(location.Structure.Resolve(), memory.Address, Address), $"Copying {StructPath}");
        return new StructLocation(new ValueLocation(memory, 0), location.Structure);
    }
}
