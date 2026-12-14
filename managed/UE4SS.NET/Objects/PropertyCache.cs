using System.Collections.Concurrent;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class PropertyCache
{
    private static readonly ConcurrentDictionary<(ObjectHandle Structure, string Name), PropertyLayout> Properties = new();
    private static readonly ConcurrentDictionary<ObjectHandle, PropertyLayout[]> Parameters = new();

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

        return Properties.GetOrAdd((handle, name), PropertyLayout.Create(data));
    }

    public static PropertyLayout[] GetParameters(nint function)
    {
        var handle = Native.Api.GetHandle(function);
        if (Parameters.TryGetValue(handle, out var cached))
        {
            return cached;
        }

        var parameters = Native.GetProperties(function)
            .Select(property => PropertyLayout.Create(Native.GetProperty(property)))
            .Where(property => property.IsParameter)
            .ToArray();
        return Parameters.GetOrAdd(handle, parameters);
    }
}
