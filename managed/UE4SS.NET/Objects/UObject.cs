using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

public unsafe class UObject(ObjectHandle handle) : IUnrealObject<UObject>, IEquatable<UObject>
{
    static string IUnrealObject<UObject>.ClassPath => "/Script/CoreUObject.Object";

    static UObject IUnrealObject<UObject>.Create(ObjectHandle handle) => new(handle);

    public ObjectHandle Handle { get; } = handle;

    public bool IsValid => Native.Api.ResolveHandle(Handle) != 0;

    public nint Address
    {
        get
        {
            var address = Native.Api.ResolveHandle(Handle);
            return address != 0 ? address : throw new StaleObjectException();
        }
    }

    public string Name => Native.GetString(StringKind.ObjectName, Address);

    public string Path => Native.GetString(StringKind.ObjectPath, Address);

    public string FullName => Native.GetString(StringKind.ObjectFullName, Address);

    public UObject Class => FromAddress(Native.Api.GetClass(Address))!;

    public static UObject? Find(string path) => FromAddress(Native.FindObject(path));

    public static UObject? FindFirst(string className) => FromAddress(Native.FindFirstOf(className));

    public static IReadOnlyList<UObject> FindAll(string className) =>
        [.. Native.FindAllOf(className).Select(address => FromAddress(address)!)];

    public static T? FindFirst<T>() where T : UObject, IUnrealObject<T> => FindFirst(GetClassName<T>())?.As<T>();

    public static IReadOnlyList<T> FindAll<T>() where T : UObject, IUnrealObject<T> =>
        [.. FindAll(GetClassName<T>()).Select(instance => instance.As<T>())];

    public bool Is<T>() where T : UObject, IUnrealObject<T>
    {
        var objectClass = Native.FindObject(T.ClassPath);
        return objectClass != 0 && Native.Api.IsA(Address, objectClass) != 0;
    }

    public bool TryAs<T>([NotNullWhen(true)] out T? result) where T : UObject, IUnrealObject<T>
    {
        result = this as T ?? (Is<T>() ? T.Create(Handle) : null);
        return result is not null;
    }

    public T As<T>() where T : UObject, IUnrealObject<T> =>
        TryAs<T>(out var result) ? result : throw new InvalidCastException($"{FullName} is not a {T.ClassPath}.");

    public T Get<T>(string propertyName)
    {
        var address = Address;
        var property = PropertyCache.Get(Native.Api.GetClass(address), propertyName);
        return PropertyValue.Read<T>(property, address + property.Offset);
    }

    public void Set<T>(string propertyName, T value)
    {
        var address = Address;
        var property = PropertyCache.Get(Native.Api.GetClass(address), propertyName);
        PropertyValue.Write(property, address + property.Offset, value);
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
        var function = Native.FindFunction(instance, functionName);
        if (function == 0)
        {
            throw new MissingMethodException(FullName, functionName);
        }

        var properties = PropertyCache.GetParameters(function);
        var parameters = properties.Where(property => !property.IsReturnValue).ToArray();
        if (parameters.Length != arguments.Length)
        {
            throw new ArgumentException($"{functionName} expects {parameters.Length} arguments but got {arguments.Length}.");
        }

        var size = (nuint)Math.Max(Native.Api.GetParametersSize(function), 1);
        var buffer = (nint)NativeMemory.AlignedAlloc(size, 16);
        NativeMemory.Clear((void*)buffer, size);
        Native.Api.InitializeParameters(function, buffer);
        try
        {
            for (var index = 0; index < parameters.Length; index++)
            {
                PropertyValue.WriteBoxed(parameters[index], buffer + parameters[index].Offset, arguments[index]);
            }

            if (Native.Api.ProcessEvent(instance, function, buffer) == 0)
            {
                throw new InvalidOperationException($"{functionName} failed. The UE4SS log contains the reason.");
            }

            if (!readReturnValue)
            {
                return default;
            }

            var returnValue = properties.FirstOrDefault(property => property.IsReturnValue)
                ?? throw new InvalidOperationException($"{functionName} has no return value.");
            return PropertyValue.Read<T>(returnValue, buffer + returnValue.Offset);
        }
        finally
        {
            Native.Api.DestroyParameters(function, buffer);
            NativeMemory.AlignedFree((void*)buffer);
        }
    }

    private static string GetClassName<T>() where T : UObject, IUnrealObject<T> => T.ClassPath[(T.ClassPath.LastIndexOf('.') + 1)..];
}
