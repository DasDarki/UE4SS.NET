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

    public static List<nint> FindAllOf(string className) => CollectItems(state =>
    {
        fixed (char* text = className)
        {
            _api.FindAllOf(text, &Collect, state);
        }
    });

    public static List<nint> GetProperties(nint structure, bool includeSuper = true) =>
        CollectItems(state => _api.VisitProperties(structure, includeSuper ? 1 : 0, &Collect, state));

    public static List<nint> GetTypes() => CollectItems(state => _api.VisitTypes(&Collect, state));

    public static List<nint> GetFunctions(nint structure) =>
        CollectItems(state => _api.VisitFunctions(structure, &Collect, state));

    public static List<(string Name, long Value)> GetEnumeration(nint enumeration)
    {
        var results = new List<(string, long)>();
        var state = GCHandle.Alloc(results);
        try
        {
            _api.VisitEnumeration(enumeration, &CollectEnumerationValue, GCHandle.ToIntPtr(state));
        }
        finally
        {
            state.Free();
        }

        return results;
    }

    public static bool TryGetType(nint address, out TypeData data)
    {
        fixed (TypeData* output = &data)
        {
            return _api.GetTypeData(address, output) != 0;
        }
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

    public static string GetString(StringKind kind, nint source) =>
        ReadText($"Reading {kind}", (buffer, capacity) => _api.GetString(kind, source, (char*)buffer, capacity));

    public static string ExportText(nint property, nint address) =>
        ReadText("Exporting a value", (buffer, capacity) => _api.ExportText(property, address, (char*)buffer, capacity));

    public static void ImportText(nint property, nint address, string text)
    {
        fixed (char* source = text)
        {
            Require(_api.ImportText(property, address, source), $"Importing '{text}'");
        }
    }

    public static void Require(int result, string operation)
    {
        if (result == 0)
        {
            throw new InvalidOperationException($"{operation} failed. The UE4SS log may contain the reason.");
        }
    }

    public static void SetString(StringKind kind, nint destination, string value)
    {
        fixed (char* text = value)
        {
            Require(_api.SetString(kind, destination, text), $"Writing {kind}");
        }
    }

    private static List<nint> CollectItems(Action<nint> visit)
    {
        var results = new List<nint>();
        var state = GCHandle.Alloc(results);
        try
        {
            visit(GCHandle.ToIntPtr(state));
        }
        finally
        {
            state.Free();
        }

        return results;
    }

    private static string ReadText(string operation, Func<nint, int, int> read)
    {
        var capacity = 256;
        while (true)
        {
            var buffer = new char[capacity];
            int length;
            fixed (char* text = buffer)
            {
                length = read((nint)text, capacity);
            }

            if (length < 0)
            {
                throw new InvalidOperationException($"{operation} failed. The UE4SS log contains the reason.");
            }

            if (length <= capacity)
            {
                return new string(buffer, 0, length);
            }

            capacity = length;
        }
    }

    [UnmanagedCallersOnly]
    private static void Collect(nint item, nint state) => ((List<nint>)GCHandle.FromIntPtr(state).Target!).Add(item);

    [UnmanagedCallersOnly]
    private static void CollectEnumerationValue(char* name, long value, nint state) =>
        ((List<(string, long)>)GCHandle.FromIntPtr(state).Target!).Add((new string(name), value));
}
