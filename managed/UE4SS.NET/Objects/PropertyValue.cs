using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class PropertyValue
{
    private static readonly MethodInfo WriteStructureMethod =
        typeof(PropertyValue).GetMethod(nameof(WriteStructure), BindingFlags.Static | BindingFlags.NonPublic)!;

    public static T Read<T>(PropertyLayout property, ValueLocation location) => ValueMarshaler<T>.Instance.Read(property, location);

    public static bool NeedsOwner<T>(PropertyLayout property) => ValueMarshaler<T>.Instance.NeedsOwner(property);

    public static T ReadCopy<T>(PropertyLayout property, nint address) => NeedsOwner<T>(property)
        ? Read<T>(property, new ValueLocation(OwnedMemory.Copy(property, address), 0))
        : Read<T>(property, ValueLocation.FromAddress(address));

    public static void Write<T>(PropertyLayout property, nint address, T value)
    {
        if (typeof(T) != typeof(bool) && IsBlittable<T>(property))
        {
            Unsafe.WriteUnaligned((void*)address, value);
            return;
        }

        WriteBoxed(property, address, value);
    }

    public static void WriteBoxed(PropertyLayout property, nint address, object? value)
    {
        switch (property.TypeName)
        {
            case "BoolProperty" when value is bool enabled:
                var target = (byte*)(address + property.BoolByteOffset);
                *target = (byte)((*target & ~property.BoolFieldMask) | (enabled ? property.BoolByteMask : 0));
                return;
            case "StrProperty" or "NameProperty" or "TextProperty" when value is string text:
                Native.SetString(GetStringKind(property), address, text);
                return;
            case "SoftObjectProperty" or "SoftClassProperty" when value is null or string or UObject:
                var path = value is UObject asset ? asset.Path : value as string;
                Native.ImportText(property.Address, address, string.IsNullOrEmpty(path) ? "None" : path);
                return;
            case "WeakObjectProperty" when value is null or UObject:
                *(ObjectHandle*)address = value is UObject weak ? weak.Handle : new ObjectHandle(-1, 0);
                return;
            case not null when IsObjectPointer(property) && value is null or UObject:
                WriteObject(property, address, (UObject?)value);
                return;
            case "StructProperty" when value is UnrealStruct structure:
                structure.CopyTo(property, address);
                return;
            case "StructProperty" when value is ValueType:
                WriteStructureMethod.MakeGenericMethod(value.GetType()).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [property, address, value], null);
                return;
            case "EnumProperty" or "ByteProperty" when value is Enum or IConvertible and not string:
                WriteInteger(property, address, ToInteger(value));
                return;
            case "ArrayProperty" when value is IEnumerable elements and not string:
                WriteArray(property, address, [.. elements.Cast<object?>()]);
                return;
            case "SetProperty" when value is IEnumerable elements and not string:
                WriteSet(property, address, [.. elements.Cast<object?>()]);
                return;
            case "MapProperty" when value is IEnumerable pairs and not string:
                WriteMap(property, address, [.. pairs.Cast<object?>()]);
                return;
        }

        if (value is not IConvertible number || value is string or bool)
        {
            throw Mismatch(property, value?.GetType());
        }

        WriteNumber(property, address, number);
    }

    public static long ReadInteger(PropertyLayout property, nint address) => property.ElementSize switch
    {
        1 => *(byte*)address,
        2 => Unsafe.ReadUnaligned<ushort>((void*)address),
        4 => Unsafe.ReadUnaligned<int>((void*)address),
        _ => Unsafe.ReadUnaligned<long>((void*)address)
    };

    public static bool IsBlittable<T>(PropertyLayout property)
    {
        var type = typeof(T);
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>() || type.IsEnum || Unsafe.SizeOf<T>() != property.ElementSize)
        {
            return false;
        }

        return property.TypeName switch
        {
            "FloatProperty" => type == typeof(float),
            "DoubleProperty" => type == typeof(double),
            "Int8Property" => type == typeof(sbyte),
            "Int16Property" => type == typeof(short),
            "IntProperty" => type == typeof(int),
            "Int64Property" => type == typeof(long),
            "UInt16Property" => type == typeof(ushort),
            "UInt32Property" => type == typeof(uint),
            "UInt64Property" => type == typeof(ulong),
            "ByteProperty" or "EnumProperty" => type == typeof(byte) || type == typeof(ushort) || type == typeof(int) || type == typeof(long),
            "StructProperty" => !type.IsPrimitive && IsPlainStructure(property),
            _ => false
        };
    }

    public static bool IsObjectPointer(PropertyLayout property) =>
        property.TypeName is "ObjectProperty" or "ObjectPtrProperty" or "ClassProperty" or "ClassPtrProperty";

    public static StringKind GetStringKind(PropertyLayout property) => property.TypeName switch
    {
        "StrProperty" => StringKind.StringValue,
        "NameProperty" => StringKind.NameValue,
        "TextProperty" => StringKind.TextValue,
        _ => throw Mismatch(property, typeof(string))
    };

    public static void Require<T>(PropertyLayout property, bool compatible)
    {
        if (!compatible)
        {
            throw Mismatch(property, typeof(T));
        }
    }

    public static InvalidCastException Mismatch(PropertyLayout property, Type? type) =>
        new($"{property.Name} is a {property.TypeName} with {property.ElementSize} bytes and cannot be used as {type?.Name ?? "null"}.");

    private static bool IsPlainStructure(PropertyLayout property)
    {
        const ulong plainOldData = 0x40000000;
        return (property.Flags & plainOldData) != 0;
    }

    private static long ToInteger(object value) => value is Enum && Enum.GetUnderlyingType(value.GetType()) == typeof(ulong)
        ? unchecked((long)Convert.ToUInt64(value, CultureInfo.InvariantCulture))
        : Convert.ToInt64(value, CultureInfo.InvariantCulture);

    private static void WriteObject(PropertyLayout property, nint address, UObject? value)
    {
        if (value is null)
        {
            *(nint*)address = 0;
            return;
        }

        var instance = value.Address;
        var requiredClass = Native.Api.GetPropertyLink(property.Address, PropertyLink.ObjectClass);
        if (requiredClass != 0 && Native.Api.IsA(instance, requiredClass) == 0)
        {
            throw new InvalidCastException($"{property.Name} cannot store {value.FullName}.");
        }

        *(nint*)address = instance;
    }

    private static void WriteArray(PropertyLayout property, nint address, object?[] values)
    {
        GameThread.VerifyAccess();
        Native.Require(Native.Api.ArrayResize(property.Address, address, values.Length), $"Resizing {property.Name}");
        var element = property.Element;
        for (var index = 0; index < values.Length; index++)
        {
            WriteBoxed(element, ((RawArray*)address)->Data + (nint)index * element.ElementSize, values[index]);
        }
    }

    private static void WriteSet(PropertyLayout property, nint address, object?[] values)
    {
        var container = new HashContainer(property, ValueLocation.FromAddress(address));
        container.Clear();
        foreach (var value in values)
        {
            container.Add(value);
        }
    }

    private static void WriteMap(PropertyLayout property, nint address, object?[] pairs)
    {
        var container = new HashContainer(property, ValueLocation.FromAddress(address));
        var entries = pairs.Select(pair => GetEntry(property, pair)).ToArray();
        container.Clear();
        foreach (var (key, value) in entries)
        {
            container.Add(key, value);
        }
    }

    private static (object? Key, object? Value) GetEntry(PropertyLayout property, object? pair)
    {
        if (pair is DictionaryEntry entry)
        {
            return (entry.Key, entry.Value);
        }

        var type = pair?.GetType();
        return type is { IsGenericType: true } && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)
            ? (type.GetProperty("Key")!.GetValue(pair), type.GetProperty("Value")!.GetValue(pair))
            : throw Mismatch(property, type);
    }

    private static void WriteNumber(PropertyLayout property, nint address, IConvertible number)
    {
        var culture = CultureInfo.InvariantCulture;
        switch (property.TypeName)
        {
            case "FloatProperty":
                Unsafe.WriteUnaligned((void*)address, number.ToSingle(culture));
                break;
            case "DoubleProperty":
                Unsafe.WriteUnaligned((void*)address, number.ToDouble(culture));
                break;
            case "Int8Property":
                *(sbyte*)address = number.ToSByte(culture);
                break;
            case "Int16Property":
                Unsafe.WriteUnaligned((void*)address, number.ToInt16(culture));
                break;
            case "IntProperty":
                Unsafe.WriteUnaligned((void*)address, number.ToInt32(culture));
                break;
            case "Int64Property":
                Unsafe.WriteUnaligned((void*)address, number.ToInt64(culture));
                break;
            case "UInt16Property":
                Unsafe.WriteUnaligned((void*)address, number.ToUInt16(culture));
                break;
            case "UInt32Property":
                Unsafe.WriteUnaligned((void*)address, number.ToUInt32(culture));
                break;
            case "UInt64Property":
                Unsafe.WriteUnaligned((void*)address, number.ToUInt64(culture));
                break;
            default:
                throw Mismatch(property, number.GetType());
        }
    }

    private static void WriteInteger(PropertyLayout property, nint address, long value)
    {
        switch (property.ElementSize)
        {
            case 1:
                *(byte*)address = unchecked((byte)value);
                break;
            case 2:
                Unsafe.WriteUnaligned((void*)address, unchecked((short)value));
                break;
            case 4:
                Unsafe.WriteUnaligned((void*)address, unchecked((int)value));
                break;
            default:
                Unsafe.WriteUnaligned((void*)address, value);
                break;
        }
    }

    private static void WriteStructure<T>(PropertyLayout property, nint address, T value)
    {
        Require<T>(property, IsBlittable<T>(property));
        Unsafe.WriteUnaligned((void*)address, value);
    }
}
