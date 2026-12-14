using System.Runtime.InteropServices;

namespace UE4SS.Runtime;

internal static unsafe class Native
{
    private static NativeApi _api;

    public static ref readonly NativeApi Api => ref _api;

    public static void Bind(NativeApi* api) => _api = *api;

    public static nint FindObject(string path)
    {
        fixed (char* text = path)
        {
            return _api.FindObject(text);
        }
    }

    public static nint FindFirstOf(string className)
    {
        fixed (char* text = className)
        {
            return _api.FindFirstOf(text);
        }
    }

    public static List<nint> FindAllOf(string className)
    {
        var results = new List<nint>();
        var state = GCHandle.Alloc(results);
        try
        {
            fixed (char* text = className)
            {
                _api.FindAllOf(text, &Collect, GCHandle.ToIntPtr(state));
            }
        }
        finally
        {
            state.Free();
        }

        return results;
    }

    public static List<nint> GetProperties(nint structure)
    {
        var results = new List<nint>();
        var state = GCHandle.Alloc(results);
        try
        {
            _api.VisitProperties(structure, &Collect, GCHandle.ToIntPtr(state));
        }
        finally
        {
            state.Free();
        }

        return results;
    }

    public static nint FindFunction(nint instance, string name)
    {
        fixed (char* text = name)
        {
            return _api.FindFunction(instance, text);
        }
    }

    public static bool TryFindProperty(nint structure, string name, out PropertyData data)
    {
        fixed (char* text = name)
        fixed (PropertyData* output = &data)
        {
            return _api.FindProperty(structure, text, output) != 0;
        }
    }

    public static PropertyData GetProperty(nint property)
    {
        PropertyData data;
        if (_api.GetProperty(property, &data) == 0)
        {
            throw new InvalidOperationException("The property layout could not be read.");
        }

        return data;
    }

    public static string GetString(StringKind kind, nint source)
    {
        var capacity = 256;
        while (true)
        {
            var buffer = new char[capacity];
            int length;
            fixed (char* text = buffer)
            {
                length = _api.GetString(kind, source, text, capacity);
            }

            if (length < 0)
            {
                throw new InvalidOperationException($"Reading {kind} failed. The UE4SS log contains the reason.");
            }

            if (length <= capacity)
            {
                return new string(buffer, 0, length);
            }

            capacity = length;
        }
    }

    public static void SetString(StringKind kind, nint destination, string value)
    {
        fixed (char* text = value)
        {
            if (_api.SetString(kind, destination, text) == 0)
            {
                throw new InvalidOperationException($"Writing {kind} failed. The UE4SS log contains the reason.");
            }
        }
    }

    [UnmanagedCallersOnly]
    private static void Collect(nint item, nint state) => ((List<nint>)GCHandle.FromIntPtr(state).Target!).Add(item);
}
