using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Reflection;

public static unsafe class Reflector
{
    public static IReadOnlyList<UObject> GetTypes()
    {
        GameThread.VerifyAccess();
        return [.. Native.GetTypes().Select(address => UObject.FromAddress(address)!)];
    }

    public static IReadOnlyList<UObject> GetFunctions(UObject type)
    {
        RequireKind(type, TypeKind.Class);
        return [.. Native.GetFunctions(type.Address).Select(address => UObject.FromAddress(address)!)];
    }

    public static UObject? GetSuper(UObject type)
    {
        RequireKind(type, TypeKind.Class);
        return UObject.FromAddress(Native.Api.GetSuper(type.Address));
    }

    public static TypeDump Capture()
    {
        GameThread.VerifyAccess();
        var types = new List<TypeDescription>();
        foreach (var address in Native.GetTypes())
        {
            if (Native.TryGetType(address, out var data))
            {
                types.Add(Describe(address, data));
            }
        }

        types.Sort((left, right) => string.CompareOrdinal(left.Path, right.Path));
        return new TypeDump(TypeDump.CurrentVersion, types);
    }

    public static TypeDescription Describe(UObject type)
    {
        var address = type.Address;
        return Native.TryGetType(address, out var data) ? Describe(address, data) : throw new ArgumentException($"{type.FullName} is not a type.", nameof(type));
    }

    private static TypeDescription Describe(nint address, TypeData data)
    {
        var kind = (TypeKind)data.Kind;
        var path = GetPath(address);
        if (kind == TypeKind.Enumeration)
        {
            return new TypeDescription(kind, path, Values: [.. Native.GetEnumeration(address).Select(entry => new EnumerationValue(entry.Name, entry.Value))]);
        }

        var super = Native.Api.GetSuper(address);
        return new TypeDescription(
            kind,
            path,
            super == 0 ? null : GetPath(super),
            data.Size,
            data.Alignment,
            data.Flags,
            DescribeProperties(address),
            kind == TypeKind.Class ? [.. Native.GetFunctions(address).Select(DescribeFunction)] : null);
    }

    private static FunctionDescription DescribeFunction(nint address)
    {
        Native.TryGetType(address, out var data);
        const ulong parameterFlag = 0x80;
        return new FunctionDescription(
            Native.GetString(StringKind.ObjectName, address),
            data.Flags,
            [.. DescribeProperties(address).Where(property => (property.Flags & parameterFlag) != 0)]);
    }

    private static List<PropertyDescription> DescribeProperties(nint structure) =>
        [.. Native.GetProperties(structure, false).Select(DescribeProperty)];

    private static PropertyDescription DescribeProperty(nint property)
    {
        var data = Native.GetProperty(property);
        return new PropertyDescription(
            Native.GetString(StringKind.PropertyName, property),
            DescribeType(property),
            data.Flags,
            data.Offset + data.BoolByteOffset,
            data.ElementSize,
            data.ArrayDimension,
            data.BoolFieldMask);
    }

    private static PropertyTypeDescription DescribeType(nint property)
    {
        var name = Native.GetString(StringKind.PropertyTypeName, property);
        return name switch
        {
            "ArrayProperty" => new PropertyTypeDescription(name, Element: DescribeLink(property, PropertyLink.ArrayElement)),
            "SetProperty" => new PropertyTypeDescription(name, Element: DescribeLink(property, PropertyLink.SetElement)),
            "MapProperty" => new PropertyTypeDescription(name, null, DescribeLink(property, PropertyLink.MapKey), DescribeLink(property, PropertyLink.MapValue)),
            "StructProperty" => new PropertyTypeDescription(name, GetReference(property, PropertyLink.Structure)),
            "EnumProperty" => new PropertyTypeDescription(name, GetReference(property, PropertyLink.Enumeration), DescribeLink(property, PropertyLink.EnumerationValue)),
            "ByteProperty" => new PropertyTypeDescription(name, GetReference(property, PropertyLink.Enumeration)),
            "ClassProperty" or "ClassPtrProperty" or "SoftClassProperty" => new PropertyTypeDescription(name, GetReference(property, PropertyLink.MetaClass)),
            "DelegateProperty" or "MulticastInlineDelegateProperty" or "MulticastSparseDelegateProperty" =>
                new PropertyTypeDescription(name, GetReference(property, PropertyLink.Signature)),
            "ObjectProperty" or "ObjectPtrProperty" or "WeakObjectProperty" or "SoftObjectProperty" or "LazyObjectProperty" or "InterfaceProperty" =>
                new PropertyTypeDescription(name, GetReference(property, PropertyLink.ObjectClass)),
            _ => new PropertyTypeDescription(name)
        };
    }

    private static PropertyTypeDescription? DescribeLink(nint property, PropertyLink link) =>
        Native.Api.GetPropertyLink(property, link) is var linked and not 0 ? DescribeType(linked) : null;

    private static string? GetReference(nint property, PropertyLink link) =>
        Native.Api.GetPropertyLink(property, link) is var linked and not 0 ? GetPath(linked) : null;

    private static string GetPath(nint address) => Native.GetString(StringKind.ObjectPath, address);

    private static void RequireKind(UObject type, TypeKind kind)
    {
        if (!Native.TryGetType(type.Address, out var data) || data.Kind != (int)kind)
        {
            throw new ArgumentException($"{type.FullName} is not a {kind}.", nameof(type));
        }
    }
}
