using System.Runtime.InteropServices;
using UE4SS.Hooks;
using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Tests;

internal static unsafe class FakeEngine
{
    public const string FunctionPath = "/Script/Game.Player:TakeDamage";
    public const nint Function = 0x1000;
    public const nint PlayerClass = 0x4000;
    public const nint Inventory = 0x5000;
    public const nint ScoresProperty = 0x3003;
    public const nint ScoresElement = 0x3004;
    public const nint InventoryProperty = 0x3005;
    public const nint CoinsProperty = 0x3006;
    public const nint DamagedProperty = 0x3007;
    public const nint Receiver = 0x6000;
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

    private static readonly Dictionary<nint, (string Name, string Type, PropertyData Data)> Members = new()
    {
        [ScoresProperty] = ("Scores", "ArrayProperty", new PropertyData { Property = ScoresProperty, Offset = 0, ElementSize = 16, ArrayDimension = 1 }),
        [InventoryProperty] = ("Inventory", "StructProperty", new PropertyData { Property = InventoryProperty, Offset = 16, ElementSize = 8, ArrayDimension = 1 }),
        [DamagedProperty] = ("OnDamaged", "MulticastInlineDelegateProperty", new PropertyData { Property = DamagedProperty, Offset = 32, ElementSize = 16, ArrayDimension = 1 }),
        [ScoresElement] = ("Scores", "IntProperty", new PropertyData { Property = ScoresElement, ElementSize = 4, ArrayDimension = 1 })
    };

    private static readonly Dictionary<nint, (string Name, string Type, PropertyData Data)> InventoryMembers = new()
    {
        [CoinsProperty] = ("Coins", "IntProperty", new PropertyData { Property = CoinsProperty, Offset = 4, ElementSize = 4, ArrayDimension = 1 })
    };

    private static readonly List<nint> Handles = [];
    private static readonly HashSet<nint> Destroyed = [];

    public static List<string> Messages { get; } = [];

    public static HashSet<long> RegisteredHooks { get; } = [];

    public static Dictionary<long, nint> Watches { get; } = [];

    public static Dictionary<nint, long> Receivers { get; } = [];

    public static HashSet<nint> BoundDelegates { get; } = [];

    public static bool FunctionLoaded { get; set; } = true;

    public static nint SkippedStack { get; private set; }

    public static nint Player { get; } = (nint)NativeMemory.AllocZeroed(64);

    public static void DestroyPlayer() => Destroyed.Add(Player);

    public static void Reset()
    {
        Messages.Clear();
        FunctionLoaded = true;
        SkippedStack = 0;
        Destroyed.Clear();
        NativeMemory.Clear((void*)Player, 64);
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
            GetParametersSize = &GetParametersSize,
            RegisterHook = &RegisterHook,
            UnregisterHook = &UnregisterHook,
            SkipOriginal = &SkipOriginal,
            GetClass = &GetClass,
            GetPropertyLink = &GetPropertyLink,
            GetTypeData = &GetTypeData,
            InitializeStructure = &InitializeStructure,
            DestroyStructure = &DestroyValue,
            CopyStructure = &CopyStructure,
            ArrayResize = &ArrayResize,
            ArrayInsert = &ArrayInsert,
            ArrayRemove = &ArrayRemove,
            WatchClass = &WatchClass,
            UnwatchClass = &UnwatchClass,
            CreateReceiver = &CreateReceiver,
            ReleaseReceiver = &ReleaseReceiver,
            BindDelegate = &BindDelegate,
            UnbindDelegate = &UnbindDelegate,
            ReallocateMemory = &ReallocateMemory
        };
        Native.Bind(&api);
        HookDispatcher.ApplyPendingChanges();
        ObjectWatchDispatcher.ApplyPendingChanges();
        GameThread.Enter();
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
    private static nint ReallocateMemory(nint memory, long size) => (nint)NativeMemory.Realloc((void*)memory, (nuint)size);

    [UnmanagedCallersOnly]
    private static void WriteLog(int level, char* message) => Messages.Add($"{level}:{new string(message)}");

    [UnmanagedCallersOnly]
    private static nint FindObject(char* path) => new string(path) switch
    {
        FunctionPath when FunctionLoaded => Function,
        "/Script/Game.Player" => PlayerClass,
        "/Script/Game.Inventory" => Inventory,
        _ => 0
    };

    [UnmanagedCallersOnly]
    private static ObjectHandle GetHandle(nint address)
    {
        if (!Handles.Contains(address))
        {
            Handles.Add(address);
        }

        return new ObjectHandle(Handles.IndexOf(address), 1);
    }

    [UnmanagedCallersOnly]
    private static nint ResolveHandle(ObjectHandle handle) =>
        handle.Index < 0 || Destroyed.Contains(Handles[handle.Index]) ? 0 : Handles[handle.Index];

    [UnmanagedCallersOnly]
    private static int GetString(StringKind kind, nint source, char* buffer, int capacity)
    {
        var text = kind switch
        {
            StringKind.PropertyName => GetEntry(source).Name,
            StringKind.PropertyTypeName => GetEntry(source).Type,
            StringKind.ObjectPath when source == Inventory => "/Script/Game.Inventory",
            _ => $"{kind}:{source:X}"
        };
        text.CopyTo(new Span<char>(buffer, capacity));
        return text.Length;
    }

    [UnmanagedCallersOnly]
    private static int FindProperty(nint structure, char* name, PropertyData* data)
    {
        var requested = new string(name);
        foreach (var property in GetEntries(structure).Values.Where(property => property.Name == requested))
        {
            *data = property.Data;
            return 1;
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static void VisitProperties(nint structure, int includeSuper, delegate* unmanaged<nint, nint, void> visitor, nint state)
    {
        foreach (var property in GetEntries(structure).Keys)
        {
            visitor(property, state);
        }
    }

    [UnmanagedCallersOnly]
    private static int GetProperty(nint property, PropertyData* data)
    {
        *data = GetEntry(property).Data;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int GetParametersSize(nint function) => 12;

    [UnmanagedCallersOnly]
    private static nint GetHookArgument(nint stack, nint property) => stack + Properties[property].Data.Offset;

    [UnmanagedCallersOnly]
    private static int RegisterHook(nint function, long token) => RegisteredHooks.Add(token) ? 1 : 0;

    [UnmanagedCallersOnly]
    private static void UnregisterHook(long token) => RegisteredHooks.Remove(token);

    [UnmanagedCallersOnly]
    private static int SkipOriginal(nint stack)
    {
        SkippedStack = stack;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static nint GetClass(nint address) => PlayerClass;

    [UnmanagedCallersOnly]
    private static nint GetPropertyLink(nint property, PropertyLink link) => (property, link) switch
    {
        (ScoresProperty, PropertyLink.ArrayElement) => ScoresElement,
        (InventoryProperty, PropertyLink.Structure) => Inventory,
        (DamagedProperty, PropertyLink.Signature) => Function,
        _ => 0
    };

    [UnmanagedCallersOnly]
    private static int GetTypeData(nint type, TypeData* data)
    {
        *data = new TypeData { Kind = 2, Size = 8, Alignment = 4 };
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int InitializeStructure(nint structure, nint address)
    {
        *(long*)address = 0;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static void DestroyValue(nint type, nint address) => *(long*)address = 0;

    [UnmanagedCallersOnly]
    private static int CopyStructure(nint structure, nint destination, nint source)
    {
        *(long*)destination = *(long*)source;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int ArrayResize(nint property, nint address, int count)
    {
        Resize((RawArray*)address, count);
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int ArrayInsert(nint property, nint address, int index, int count)
    {
        var array = (RawArray*)address;
        if (index < 0 || index > array->Count)
        {
            return 0;
        }

        var previousCount = array->Count;
        Resize(array, previousCount + count);
        var values = new Span<int>((void*)array->Data, array->Count);
        values[index..previousCount].CopyTo(values[(index + count)..]);
        values.Slice(index, count).Clear();
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int ArrayRemove(nint property, nint address, int index, int count)
    {
        var array = (RawArray*)address;
        if (index < 0 || index > array->Count - count)
        {
            return 0;
        }

        var values = new Span<int>((void*)array->Data, array->Count);
        values[(index + count)..].CopyTo(values[index..]);
        Resize(array, array->Count - count);
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int WatchClass(nint type, long token) => Watches.TryAdd(token, type) ? 1 : 0;

    [UnmanagedCallersOnly]
    private static void UnwatchClass(long token) => Watches.Remove(token);

    [UnmanagedCallersOnly]
    private static nint CreateReceiver(long token)
    {
        Receivers[Receiver] = token;
        return Receiver;
    }

    [UnmanagedCallersOnly]
    private static void ReleaseReceiver(nint receiver) => Receivers.Remove(receiver);

    [UnmanagedCallersOnly]
    private static int BindDelegate(nint property, nint owner, nint address, nint receiver) => BoundDelegates.Add(address) ? 1 : 0;

    [UnmanagedCallersOnly]
    private static int UnbindDelegate(nint property, nint owner, nint address, nint receiver) => BoundDelegates.Remove(address) ? 1 : 0;

    private static void Resize(RawArray* array, int count)
    {
        var data = (int*)NativeMemory.AllocZeroed((nuint)Math.Max(count, 1), sizeof(int));
        new Span<int>((void*)array->Data, Math.Min(array->Count, count)).CopyTo(new Span<int>(data, count));
        NativeMemory.Free((void*)array->Data);
        *array = new RawArray { Data = (nint)data, Count = count, Capacity = count };
    }

    private static Dictionary<nint, (string Name, string Type, PropertyData Data)> GetEntries(nint structure) => structure switch
    {
        Function => Properties,
        Inventory => InventoryMembers,
        _ => Members
    };

    private static (string Name, string Type, PropertyData Data) GetEntry(nint property) =>
        Properties.TryGetValue(property, out var entry) || Members.TryGetValue(property, out entry) ? entry : InventoryMembers[property];
}
