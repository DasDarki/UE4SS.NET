using System.Runtime.CompilerServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal abstract class ValueMarshaler<T>
{
    public static ValueMarshaler<T> Instance { get; } = (ValueMarshaler<T>)ValueMarshalerFactory.Create(typeof(T));

    public virtual bool NeedsOwner(PropertyLayout property) => false;

    public abstract T Read(PropertyLayout property, ValueLocation location);
}

internal static class ValueMarshalerFactory
{
    public static object Create(Type type)
    {
        if (type == typeof(bool))
        {
            return new BoolMarshaler();
        }

        if (type == typeof(string))
        {
            return new StringMarshaler();
        }

        if (type == typeof(object))
        {
            return new DynamicMarshaler();
        }

        if (type == typeof(UObject))
        {
            return new ObjectMarshaler();
        }

        if (type == typeof(UnrealStruct))
        {
            return new StructMarshaler();
        }

        return Activator.CreateInstance(GetGenericMarshaler(type))!;
    }

    private static Type GetGenericMarshaler(Type type)
    {
        if (Implements(type, typeof(IUnrealObject<>)))
        {
            return typeof(ObjectMarshaler<>).MakeGenericType(type);
        }

        if (Implements(type, typeof(IUnrealStruct<>)))
        {
            return typeof(StructMarshaler<>).MakeGenericType(type);
        }

        if (type.IsSZArray)
        {
            return typeof(ArraySnapshotMarshaler<>).MakeGenericType(type.GetElementType()!);
        }

        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var marshaler = definition == typeof(UnrealArray<>) ? typeof(ArrayMarshaler<>)
                : definition == typeof(UnrealSet<>) ? typeof(SetMarshaler<>)
                : definition == typeof(UnrealMap<,>) ? typeof(MapMarshaler<,>)
                : definition == typeof(Dictionary<,>) ? typeof(MapSnapshotMarshaler<,>)
                : null;
            if (marshaler is not null)
            {
                return marshaler.MakeGenericType(type.GetGenericArguments());
            }
        }

        if (type.IsEnum)
        {
            return typeof(EnumMarshaler<>).MakeGenericType(type);
        }

        return (type.IsValueType ? typeof(BlittableMarshaler<>) : typeof(UnsupportedMarshaler<>)).MakeGenericType(type);
    }

    private static bool Implements(Type type, Type definition) => type.GetInterfaces().Any(candidate =>
        candidate.IsGenericType && candidate.GetGenericTypeDefinition() == definition && candidate.GetGenericArguments()[0] == type);
}

internal sealed unsafe class BoolMarshaler : ValueMarshaler<bool>
{
    public override bool Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<bool>(property, property.TypeName == "BoolProperty");
        return (*(byte*)(location.Address + property.BoolByteOffset) & property.BoolFieldMask) != 0;
    }
}

internal sealed class StringMarshaler : ValueMarshaler<string>
{
    public override string Read(PropertyLayout property, ValueLocation location) => property.TypeName switch
    {
        "SoftObjectProperty" or "SoftClassProperty" => Native.ExportText(property.Address, location.Address) is var path and not "None" ? path : "",
        _ => Native.GetString(PropertyValue.GetStringKind(property), location.Address)
    };
}

internal sealed unsafe class ObjectMarshaler : ValueMarshaler<UObject?>
{
    public override UObject? Read(PropertyLayout property, ValueLocation location) => ReadObject(property, location.Address, typeof(UObject));

    public static UObject? ReadObject(PropertyLayout property, nint address, Type type)
    {
        if (property.TypeName == "WeakObjectProperty")
        {
            var handle = *(ObjectHandle*)address;
            return Native.Api.ResolveHandle(handle) != 0 ? new UObject(handle) : null;
        }

        if (!PropertyValue.IsObjectPointer(property) && property.TypeName != "InterfaceProperty")
        {
            throw PropertyValue.Mismatch(property, type);
        }

        return UObject.FromAddress(*(nint*)address);
    }
}

internal sealed class ObjectMarshaler<T> : ValueMarshaler<T?> where T : UObject, IUnrealObject<T>
{
    public override T? Read(PropertyLayout property, ValueLocation location) =>
        ObjectMarshaler.ReadObject(property, location.Address, typeof(T))?.As<T>();
}

internal sealed class StructMarshaler : ValueMarshaler<UnrealStruct>
{
    public override bool NeedsOwner(PropertyLayout property) => true;

    public override UnrealStruct Read(PropertyLayout property, ValueLocation location) => new(new StructLocation(location, property.Structure));
}

internal sealed class StructMarshaler<T> : ValueMarshaler<T> where T : UnrealStruct, IUnrealStruct<T>
{
    private volatile object? _verifiedStructure;

    public override bool NeedsOwner(PropertyLayout property) => true;

    public override T Read(PropertyLayout property, ValueLocation location)
    {
        var structure = property.Structure;
        if (_verifiedStructure is not ObjectHandle verified || verified != structure)
        {
            PropertyValue.Require<T>(property, Native.GetString(StringKind.ObjectPath, structure.Resolve()) == T.StructPath);
            _verifiedStructure = structure;
        }

        return T.Create(new StructLocation(location, structure));
    }
}

internal sealed class ArrayMarshaler<T> : ValueMarshaler<UnrealArray<T>>
{
    public override bool NeedsOwner(PropertyLayout property) => true;

    public override UnrealArray<T> Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<UnrealArray<T>>(property, property.TypeName == "ArrayProperty");
        return new UnrealArray<T>(property, location);
    }
}

internal sealed class ArraySnapshotMarshaler<T> : ValueMarshaler<T[]>
{
    public override bool NeedsOwner(PropertyLayout property) => PropertyValue.NeedsOwner<T>(property.Element);

    public override T[] Read(PropertyLayout property, ValueLocation location) => property.TypeName == "SetProperty"
        ? [.. new UnrealSet<T>(property, location)]
        : ValueMarshaler<UnrealArray<T>>.Instance.Read(property, location).ToArray();
}

internal sealed class SetMarshaler<T> : ValueMarshaler<UnrealSet<T>>
{
    public override bool NeedsOwner(PropertyLayout property) => true;

    public override UnrealSet<T> Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<UnrealSet<T>>(property, property.TypeName == "SetProperty");
        return new UnrealSet<T>(property, location);
    }
}

internal sealed class MapMarshaler<TKey, TValue> : ValueMarshaler<UnrealMap<TKey, TValue>>
{
    public override bool NeedsOwner(PropertyLayout property) => true;

    public override UnrealMap<TKey, TValue> Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<UnrealMap<TKey, TValue>>(property, property.TypeName == "MapProperty");
        return new UnrealMap<TKey, TValue>(property, location);
    }
}

internal sealed class MapSnapshotMarshaler<TKey, TValue> : ValueMarshaler<Dictionary<TKey, TValue>> where TKey : notnull
{
    public override bool NeedsOwner(PropertyLayout property) =>
        PropertyValue.NeedsOwner<TKey>(property.Element) || PropertyValue.NeedsOwner<TValue>(property.MapValue);

    public override Dictionary<TKey, TValue> Read(PropertyLayout property, ValueLocation location) =>
        new(ValueMarshaler<UnrealMap<TKey, TValue>>.Instance.Read(property, location));
}

internal sealed class EnumMarshaler<T> : ValueMarshaler<T> where T : struct, Enum
{
    public override T Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<T>(property, property.TypeName is "EnumProperty" or "ByteProperty");
        return (T)Enum.ToObject(typeof(T), PropertyValue.ReadInteger(property, location.Address));
    }
}

internal sealed unsafe class BlittableMarshaler<T> : ValueMarshaler<T>
{
    public override T Read(PropertyLayout property, ValueLocation location)
    {
        PropertyValue.Require<T>(property, PropertyValue.IsBlittable<T>(property));
        return Unsafe.ReadUnaligned<T>((void*)location.Address);
    }
}

internal sealed class UnsupportedMarshaler<T> : ValueMarshaler<T>
{
    public override T Read(PropertyLayout property, ValueLocation location) => throw PropertyValue.Mismatch(property, typeof(T));
}

internal sealed unsafe class DynamicMarshaler : ValueMarshaler<object?>
{
    public override bool NeedsOwner(PropertyLayout property) =>
        property.TypeName is "StructProperty" or "ArrayProperty" or "SetProperty" or "MapProperty";

    public override object? Read(PropertyLayout property, ValueLocation location) => property.TypeName switch
    {
        "BoolProperty" => PropertyValue.Read<bool>(property, location),
        "StrProperty" or "NameProperty" or "TextProperty" or "SoftObjectProperty" or "SoftClassProperty" => PropertyValue.Read<string>(property, location),
        "FloatProperty" => *(float*)location.Address,
        "DoubleProperty" => *(double*)location.Address,
        "Int8Property" => *(sbyte*)location.Address,
        "Int16Property" => *(short*)location.Address,
        "IntProperty" => *(int*)location.Address,
        "Int64Property" => *(long*)location.Address,
        "UInt16Property" => *(ushort*)location.Address,
        "UInt32Property" => *(uint*)location.Address,
        "UInt64Property" => *(ulong*)location.Address,
        "ByteProperty" or "EnumProperty" => PropertyValue.ReadInteger(property, location.Address),
        "StructProperty" => PropertyValue.Read<UnrealStruct>(property, location),
        "ArrayProperty" => PropertyValue.Read<UnrealArray<object?>>(property, location),
        "SetProperty" => PropertyValue.Read<UnrealSet<object?>>(property, location),
        "MapProperty" => PropertyValue.Read<UnrealMap<object, object?>>(property, location),
        "WeakObjectProperty" or "InterfaceProperty" => PropertyValue.Read<UObject?>(property, location),
        _ when PropertyValue.IsObjectPointer(property) => PropertyValue.Read<UObject?>(property, location),
        _ => Native.ExportText(property.Address, location.Address)
    };
}
