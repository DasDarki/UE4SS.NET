using System.Collections.Concurrent;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class PropertyCache
{
    private static readonly ConcurrentDictionary<(ObjectHandle Structure, string Name), PropertyLayout> Properties = new();
    private static readonly ConcurrentDictionary<(ObjectHandle Class, string Name), ObjectHandle> Functions = new();
    private static readonly ConcurrentDictionary<ObjectHandle, FunctionLayout> Layouts = new();

    public static PropertyLayout Get(nint structure, string name)
    {
        var handle = Native.Api.GetHandle(structure);
        if (Properties.TryGetValue((handle, name), out var cached))
        {
            return cached;
        }

        if (!Native.TryFindProperty(structure, name, out var data))
        {
            throw new MissingMemberException(Native.GetString(StringKind.ObjectPath, structure), name);
        }

        return Properties.GetOrAdd((handle, name), PropertyLayout.Create(data, handle));
    }

    public static nint FindFunction(nint instance, string name)
    {
        var key = (Native.Api.GetHandle(Native.Api.GetClass(instance)), name);
        if (Functions.TryGetValue(key, out var cached) && Native.Api.ResolveHandle(cached) is var known and not 0)
        {
            return known;
        }

        var function = Native.FindFunction(instance, name);
        if (function != 0)
        {
            Functions[key] = Native.Api.GetHandle(function);
        }

        return function;
    }

    public static FunctionLayout GetFunction(nint function)
    {
        var handle = Native.Api.GetHandle(function);
        return Layouts.TryGetValue(handle, out var cached)
            ? cached
            : Layouts.GetOrAdd(handle, FunctionLayout.Create(function, handle));
    }
}
