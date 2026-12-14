using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class PropertyValue
{
    private static readonly MethodInfo CreateObjectMethod = GetMethod(nameof(CreateObject));
    private static readonly MethodInfo WriteStructureMethod = GetMethod(nameof(WriteStructure));

    public static T Read<T>(PropertyLayout property, nint address)
    {
        if (typeof(T) == typeof(bool))
        {
            RequireType<T>(property, property.TypeName == "BoolProperty");
            return (T)(object)((*(byte*)(address + property.BoolByteOffset) & property.BoolFieldMask) != 0);
        }

        if (typeof(T) == typeof(string))
        {
            return (T)(object)Native.GetString(GetStringKind(property), address);
        }

        if (typeof(T).IsAssignableTo(typeof(UObject)))
        {
            RequireType<T>(property, IsObjectPointer(property));
            var value = UObject.FromAddress(*(nint*)address);
            return value is null || typeof(T) == typeof(UObject)
                ? (T)(object)value!
                : (T)CreateObjectMethod.MakeGenericMethod(typeof(T)).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [value], null)!;
        }

        RequireType<T>(property, IsCompatible<T>(property));
        return Unsafe.ReadUnaligned<T>((void*)address);
    }

    public static void Write<T>(PropertyLayout property, nint address, T value)
    {
        if (typeof(T) != typeof(bool) && IsCompatible<T>(property))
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
            case not null when IsObjectPointer(property) && value is null or UObject:
                *(nint*)address = value is UObject instance ? instance.Address : 0;
                return;
            case "StructProperty" when value is ValueType:
                WriteStructureMethod.MakeGenericMethod(value.GetType()).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [property, address, value], null);
                return;
            case "EnumProperty" or "ByteProperty" when value is Enum or IConvertible and not string:
                WriteInteger(property, address, Convert.ToInt64(value, CultureInfo.InvariantCulture));
                return;
        }

        if (value is not IConvertible number || value is string or bool)
        {
            throw Mismatch(property, value?.GetType());
        }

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
                throw Mismatch(property, value.GetType());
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
        RequireType<T>(property, IsCompatible<T>(property));
        Unsafe.WriteUnaligned((void*)address, value);
    }

    private static UObject CreateObject<T>(UObject value) where T : UObject, IUnrealObject<T> => value.As<T>();

    private static bool IsCompatible<T>(PropertyLayout property)
    {
        var type = typeof(T);
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>() || Unsafe.SizeOf<T>() != property.ElementSize)
        {
            return false;
        }

        if (type.IsEnum)
        {
            return property.TypeName is "EnumProperty" or "ByteProperty";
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
            "StructProperty" => !type.IsPrimitive,
            _ => false
        };
    }

    private static bool IsObjectPointer(PropertyLayout property) =>
        property.TypeName is "ObjectProperty" or "ObjectPtrProperty" or "ClassProperty" or "ClassPtrProperty";

    private static StringKind GetStringKind(PropertyLayout property) => property.TypeName switch
    {
        "StrProperty" => StringKind.StringValue,
        "NameProperty" => StringKind.NameValue,
        "TextProperty" => StringKind.TextValue,
        _ => throw Mismatch(property, typeof(string))
    };

    private static void RequireType<T>(PropertyLayout property, bool compatible)
    {
        if (!compatible)
        {
            throw Mismatch(property, typeof(T));
        }
    }

    private static InvalidCastException Mismatch(PropertyLayout property, Type? type) =>
        new($"{property.Name} is a {property.TypeName} with {property.ElementSize} bytes and cannot be used as {type?.Name ?? "null"}.");

    private static MethodInfo GetMethod(string name) =>
        typeof(PropertyValue).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!;
}
