using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

public unsafe class UObject(ObjectHandle handle) : IUnrealObject<UObject>, IEquatable<UObject>, IMemoryOwner
{
    static string IUnrealObject<UObject>.ClassPath => "/Script/CoreUObject.Object";

    static UObject IUnrealObject<UObject>.Create(ObjectHandle handle) => new(handle);

    public ObjectHandle Handle { get; } = handle;

    public bool IsValid => Native.Api.ResolveHandle(Handle) != 0;

    public nint Address => Handle.Resolve();

    public string Name => Native.GetString(StringKind.ObjectName, Address);

    public string Path => Native.GetString(StringKind.ObjectPath, Address);

    public string FullName => Native.GetString(StringKind.ObjectFullName, Address);

    public UObject Class => FromAddress(Native.Api.GetClass(Address))!;

    public UObject? Outer => FromAddress(Native.Api.GetOuter(Address));

    public static UObject? Find(string path) => FromAddress(Native.FindObject(path));

    public static UObject? FindFirst(string className) => FromAddress(Native.FindFirstOf(className));

    public static IReadOnlyList<UObject> FindAll(string className) =>
        [.. Native.FindAllOf(className).Select(address => FromAddress(address)!)];

    public static T? FindFirst<T>() where T : UObject, IUnrealObject<T> => FindFirst(GetClassName<T>())?.As<T>();

    public static IReadOnlyList<T> FindAll<T>() where T : UObject, IUnrealObject<T> =>
        [.. FindAll(GetClassName<T>()).Select(instance => instance.As<T>())];

    public static T GetDefault<T>() where T : UObject, IUnrealObject<T> =>
        FromAddress(Native.Api.GetDefaultObject(GetClassAddress<T>()))?.As<T>()
        ?? throw new InvalidOperationException($"{T.ClassPath} has no default object.");

    public static UObject Construct(UObject objectClass, UObject outer)
    {
        GameThread.VerifyAccess();
        var type = objectClass.Address;
        if (!Native.TryGetType(type, out var data) || data.Kind != (int)Reflection.TypeKind.Class)
        {
            throw new ArgumentException($"{objectClass.FullName} is not a class.", nameof(objectClass));
        }

        return FromAddress(Native.Api.ConstructObject(type, outer.Address))
            ?? throw new InvalidOperationException($"Creating a {objectClass.Name} failed. The UE4SS log contains the reason.");
    }

    public static T Construct<T>(UObject outer) where T : UObject, IUnrealObject<T> =>
        Construct(FromAddress(GetClassAddress<T>())!, outer).As<T>();

    public bool IsA(UObject objectClass) => Native.Api.IsA(Address, objectClass.Address) != 0;

    public bool Is<T>() where T : UObject, IUnrealObject<T>
    {
        var objectClass = ClassCache<T>.Find();
        return objectClass != 0 && Native.Api.IsA(Address, objectClass) != 0;
    }

    public bool TryAs<T>([NotNullWhen(true)] out T? result) where T : UObject, IUnrealObject<T>
    {
        result = this as T ?? (Is<T>() ? T.Create(Handle) : null);
        return result is not null;
    }

    public T As<T>() where T : UObject, IUnrealObject<T> =>
        TryAs<T>(out var result) ? result : throw new InvalidCastException($"{FullName} is not a {T.ClassPath}.");

    public T Get<T>(string propertyName, int index = 0)
    {
        var property = GetProperty(propertyName);
        return PropertyValue.Read<T>(property, new ValueLocation(this, property.GetOffset(index)));
    }

    public void Set<T>(string propertyName, T value, int index = 0)
    {
        var property = GetProperty(propertyName);
        PropertyValue.Write(property, Address + property.GetOffset(index), value);
    }

    public string ExportText(string propertyName)
    {
        var property = GetProperty(propertyName);
        return Native.ExportText(property.Address, Address + property.Offset);
    }

    public void ImportText(string propertyName, string text)
    {
        GameThread.VerifyAccess();
        var property = GetProperty(propertyName);
        Native.ImportText(property.Address, Address + property.Offset, text);
    }

    public void Call(string functionName, params ReadOnlySpan<object?> arguments) => Invoke<object>(functionName, arguments, false);

    public T Call<T>(string functionName, params ReadOnlySpan<object?> arguments) => Invoke<T>(functionName, arguments, true)!;

    public bool Equals(UObject? other) => other is not null && other.Handle == Handle;

    public override bool Equals(object? obj) => Equals(obj as UObject);

    public override int GetHashCode() => Handle.GetHashCode();

    public override string ToString() => IsValid ? FullName : "Stale object";

    internal static UObject? FromAddress(nint address) => address == 0 ? null : new UObject(Native.Api.GetHandle(address));

    private T? Invoke<T>(string functionName, ReadOnlySpan<object?> arguments, bool readReturnValue)
    {
        GameThread.VerifyAccess();
        var instance = Address;
        var function = PropertyCache.FindFunction(instance, functionName);
        if (function == 0)
        {
            throw new MissingMethodException(FullName, functionName);
        }

        var layout = PropertyCache.GetFunction(function);
        var parameters = layout.Parameters;
        if (parameters.Length != arguments.Length)
        {
            throw new ArgumentException($"{functionName} expects {parameters.Length} arguments but got {arguments.Length}.");
        }

        var size = (nuint)Math.Max(layout.Size, 1);
        var buffer = (nint)NativeMemory.AlignedAlloc(size, 16);
        NativeMemory.Clear((void*)buffer, size);
        Native.Api.InitializeParameters(function, buffer);
        try
        {
            for (var index = 0; index < parameters.Length; index++)
            {
                WriteArgument(parameters[index], buffer + parameters[index].Offset, arguments[index]);
            }

            if (Native.Api.ProcessEvent(instance, function, buffer) == 0)
            {
                throw new InvalidOperationException($"{functionName} failed. The UE4SS log contains the reason.");
            }

            for (var index = 0; index < parameters.Length; index++)
            {
                (arguments[index] as IReference)?.Read(parameters[index], buffer + parameters[index].Offset);
            }

            if (!readReturnValue)
            {
                return default;
            }

            var returnValue = layout.ReturnValue
                ?? throw new InvalidOperationException($"{functionName} has no return value.");
            return PropertyValue.ReadCopy<T>(returnValue, buffer + returnValue.Offset);
        }
        finally
        {
            Native.Api.DestroyParameters(function, buffer);
            NativeMemory.AlignedFree((void*)buffer);
        }
    }

    private static void WriteArgument(PropertyLayout property, nint address, object? argument)
    {
        if (argument is not IReference reference)
        {
            PropertyValue.WriteBoxed(property, address, argument);
        }
        else if (reference.HasInitialValue)
        {
            reference.Write(property, address);
        }
    }

    private static nint GetClassAddress<T>() where T : UObject, IUnrealObject<T> => ClassCache<T>.Find() is var address and not 0
        ? address
        : throw new InvalidOperationException($"{T.ClassPath} is not loaded.");

    private PropertyLayout GetProperty(string name) => PropertyCache.Get(Native.Api.GetClass(Address), name);

    private static string GetClassName<T>() where T : UObject, IUnrealObject<T> => T.ClassPath[(T.ClassPath.LastIndexOf('.') + 1)..];
}
