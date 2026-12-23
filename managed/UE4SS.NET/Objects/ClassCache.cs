using System.Runtime.CompilerServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class ClassCache<T> where T : UObject, IUnrealObject<T>
{
    private static StrongBox<ObjectHandle>? _handle;

    public static nint Find()
    {
        var cached = Volatile.Read(ref _handle) is { } handle ? Native.Api.ResolveHandle(handle.Value) : 0;
        if (cached != 0)
        {
            return cached;
        }

        var address = Native.FindObject(T.ClassPath);
        if (address != 0)
        {
            Volatile.Write(ref _handle, new StrongBox<ObjectHandle>(Native.Api.GetHandle(address)));
        }

        return address;
    }
}
