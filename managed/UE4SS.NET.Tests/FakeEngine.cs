using System.Runtime.InteropServices;
using UE4SS.Hooks;
using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Tests;

internal static unsafe class FakeEngine
{
    public const string FunctionPath = "/Script/Game.Player:TakeDamage";
    public const nint Function = 0x1000;
    public const nint Player = 0x2000;
    public const nint DamageProperty = 0x3000;
    public const nint InvincibleProperty = 0x3001;
    public const nint ReturnProperty = 0x3002;

    private static readonly Dictionary<nint, (string Name, string Type, PropertyData Data)> Properties = new()
    {
        [DamageProperty] = ("Damage", "FloatProperty", new PropertyData { Property = DamageProperty, Flags = 0x80, Offset = 0, ElementSize = 4 }),
        [InvincibleProperty] = ("bInvincible", "BoolProperty", new PropertyData
        {
            Property = InvincibleProperty, Flags = 0x80, Offset = 4, ElementSize = 1, BoolFieldMask = 2, BoolByteMask = 2
        }),
        [ReturnProperty] = ("ReturnValue", "IntProperty", new PropertyData { Property = ReturnProperty, Flags = 0x480, Offset = 8, ElementSize = 4 })
    };

    public static List<string> Messages { get; } = [];

    public static HashSet<long> RegisteredHooks { get; } = [];

    public static bool FunctionLoaded { get; set; } = true;

    public static void Reset()
    {
        Messages.Clear();
        FunctionLoaded = true;
        var api = new NativeApi
        {
            Log = &WriteLog,
            FindObject = &FindObject,
            GetHandle = &GetHandle,
            ResolveHandle = &ResolveHandle,
            GetString = &GetString,
            FindProperty = &FindProperty,
            VisitProperties = &VisitProperties,
            GetProperty = &GetProperty,
            GetHookArgument = &GetHookArgument,
            RegisterHook = &RegisterHook,
            UnregisterHook = &UnregisterHook
        };
        Native.Bind(&api);
        HookDispatcher.ApplyPendingChanges();
    }

    public static void Fire(HookPhase phase, byte* arguments, int* result = null)
    {
        var frame = new HookFrame { Object = Player, Function = Function, Stack = (nint)arguments, Result = (nint)result };
        foreach (var token in RegisteredHooks.ToArray())
        {
            HookDispatcher.Dispatch(token, phase, &frame);
        }
    }

    [UnmanagedCallersOnly]
    private static void WriteLog(int level, char* message) => Messages.Add($"{level}:{new string(message)}");

    [UnmanagedCallersOnly]
    private static nint FindObject(char* path) => FunctionLoaded && new string(path) == FunctionPath ? Function : 0;

    [UnmanagedCallersOnly]
    private static ObjectHandle GetHandle(nint address) => new((int)address, 1);

    [UnmanagedCallersOnly]
    private static nint ResolveHandle(ObjectHandle handle) => handle.Index;

    [UnmanagedCallersOnly]
    private static int GetString(StringKind kind, nint source, char* buffer, int capacity)
    {
        var text = kind switch
        {
            StringKind.PropertyName => Properties[source].Name,
            StringKind.PropertyTypeName => Properties[source].Type,
            _ => $"{kind}:{source:X}"
        };
        text.CopyTo(new Span<char>(buffer, capacity));
        return text.Length;
    }

    [UnmanagedCallersOnly]
    private static int FindProperty(nint structure, char* name, PropertyData* data)
    {
        var requested = new string(name);
        foreach (var property in Properties.Values.Where(property => property.Name == requested))
        {
            *data = property.Data;
            return 1;
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static void VisitProperties(nint structure, delegate* unmanaged<nint, nint, void> visitor, nint state)
    {
        foreach (var property in Properties.Keys)
        {
            visitor(property, state);
        }
    }

    [UnmanagedCallersOnly]
    private static int GetProperty(nint property, PropertyData* data)
    {
        *data = Properties[property].Data;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static nint GetHookArgument(nint stack, nint property) => stack + Properties[property].Data.Offset;

    [UnmanagedCallersOnly]
    private static int RegisterHook(nint function, long token) => RegisteredHooks.Add(token) ? 1 : 0;

    [UnmanagedCallersOnly]
    private static void UnregisterHook(long token) => RegisteredHooks.Remove(token);
}
