using UE4SS.Runtime;

namespace UE4SS.Objects;

internal sealed class PropertyLayout(PropertyData data, string name, string typeName)
{
    private const ulong ParameterFlag = 0x80;
    private const ulong ReturnParameterFlag = 0x400;

    public nint Address => data.Property;

    public string Name { get; } = name;

    public string TypeName { get; } = typeName;

    public int Offset => data.Offset;

    public int ElementSize => data.ElementSize;

    public int BoolByteOffset => data.BoolByteOffset;

    public byte BoolFieldMask => (byte)data.BoolFieldMask;

    public byte BoolByteMask => (byte)data.BoolByteMask;

    public bool IsParameter => (data.Flags & ParameterFlag) != 0;

    public bool IsReturnValue => (data.Flags & ReturnParameterFlag) != 0;

    public static PropertyLayout Create(PropertyData data) => new(
        data,
        Native.GetString(StringKind.PropertyName, data.Property),
        Native.GetString(StringKind.PropertyTypeName, data.Property));
}
