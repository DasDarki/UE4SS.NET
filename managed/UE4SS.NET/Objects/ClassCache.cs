using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class ClassCache<T> where T : UObject, IUnrealObject<T>
{
    private static ObjectHandle _handle = new(-1, 0);

    public static nint Find()
    {
        var cached = _handle.Index < 0 ? 0 : Native.Api.ResolveHandle(_handle);
        if (cached != 0)
        {
            return cached;
        }

        var address = Native.FindObject(T.ClassPath);
        if (address != 0)
        {
            _handle = Native.Api.GetHandle(address);
        }

        return address;
    }
}
