using UE4SS.Runtime;

namespace UE4SS.Objects;

internal sealed unsafe class PropertyLayout(PropertyData data, string name, string typeName, ObjectHandle owner)
{
    private const ulong ParameterFlag = 0x80;
    private const ulong ReturnParameterFlag = 0x400;

    private PropertyLayout? _element;
    private PropertyLayout? _mapValue;
    private ObjectHandle? _structure;

    public nint Address => data.Property;

    public ObjectHandle Owner { get; } = owner;

    public string Name { get; } = name;

    public string TypeName { get; } = typeName;

    public ulong Flags => data.Flags;

    public int Offset => data.Offset;

    public int ElementSize => data.ElementSize;

    public int ArrayDimension => data.ArrayDimension;

    public int BoolByteOffset => data.BoolByteOffset;

    public byte BoolFieldMask => (byte)data.BoolFieldMask;

    public byte BoolByteMask => (byte)data.BoolByteMask;

    public bool IsParameter => (data.Flags & ParameterFlag) != 0;

    public bool IsReturnValue => (data.Flags & ReturnParameterFlag) != 0;

    public PropertyLayout Element => _element ??= GetProperty(TypeName switch
    {
        "ArrayProperty" => PropertyLink.ArrayElement,
        "SetProperty" => PropertyLink.SetElement,
        "MapProperty" => PropertyLink.MapKey,
        _ => throw new InvalidOperationException($"{Name} is a {TypeName} and has no elements.")
    });

    public PropertyLayout MapValue => _mapValue ??= GetProperty(PropertyLink.MapValue);

    public ObjectHandle Structure => _structure ??= Native.Api.GetHandle(GetLink(PropertyLink.Structure));

    public int GetOffset(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Math.Max(ArrayDimension, 1));
        return Offset + index * ElementSize;
    }

    public nint GetLink(PropertyLink link)
    {
        var address = Native.Api.GetPropertyLink(Address, link);
        return address != 0 ? address : throw new InvalidOperationException($"{Name} is a {TypeName} without {link}.");
    }

    public static PropertyLayout Create(PropertyData data, ObjectHandle owner) => new(
        data,
        Native.GetString(StringKind.PropertyName, data.Property),
        Native.GetString(StringKind.PropertyTypeName, data.Property),
        owner);

    private PropertyLayout GetProperty(PropertyLink link) => Create(Native.GetProperty(GetLink(link)), Owner);
}
