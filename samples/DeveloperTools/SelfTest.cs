using UE4SS;
using UE4SS.Hooks;
using UE4SS.Objects;
using UE4SS.Reflection;

namespace DeveloperTools;

internal sealed class SelfTest(Mod mod, TestReport report, TypeDump types)
{
    private const string MathLibrary = "/Script/Engine.KismetMathLibrary";
    private const uint NativeFunction = 0x400;

    private static readonly TimeSpan ActivationDelay = TimeSpan.FromMilliseconds(200);

    private readonly TypeDescription[] _structures =
    [
        .. types.Types
            .Where(type => type.Kind == TypeKind.Structure && type.Path.StartsWith("/Script/", StringComparison.Ordinal))
            .OrderBy(type => type.Size)
    ];

    private static UObject Math => FindDefault("KismetMathLibrary");

    private static UObject Strings => FindDefault("KismetStringLibrary");

    public async Task RunAsync()
    {
        await RunAsync("Boolean property", TestBooleanProperty);
        await RunAsync("Call with numbers", TestNumbers);
        await RunAsync("Call with strings", TestStrings);
        await RunAsync("Names and texts", TestNamesAndTexts);
        await RunAsync("Structs and out parameters", TestStructures);
        await RunAsync("String arrays", TestStringArrays);
        await RunAsync("Characters", TestCharacters);
        await report.RunAsync("Game thread after await", TestGameThreadAsync);
        await report.RunAsync("Native hook changes values", TestNativeHookAsync);
        await report.RunAsync("Native hook skips the original", TestNativeSkipAsync);
        await report.RunAsync("Removed hook stays silent", TestRemovedHookAsync);
        await report.RunAsync("Object watcher", TestObjectWatcherAsync);
        await report.RunAsync("Multicast delegate", TestMulticastDelegateAsync);
        await RunAsync("Array container", () => TestArray(FindProperty("ArrayProperty")));
        await RunAsync("Map container", () => TestMap(FindProperty("MapProperty")));
        await RunAsync("Set container", () => TestSet(FindProperty("SetProperty")));
        await RunAsync("Soft reference", TestSoftReference);
        await report.RunAsync("Script hook skips the original", TestScriptHookAsync);
        await report.RunAsync("Hot reload", TestHotReloadAsync);
    }

    private static string TestBooleanProperty()
    {
        var controller = FindController();
        var original = controller.Get<bool>("bShowMouseCursor");
        controller.Set("bShowMouseCursor", !original);
        var changed = controller.Get<bool>("bShowMouseCursor");
        controller.Set("bShowMouseCursor", original);
        Require(changed != original && controller.Get<bool>("bShowMouseCursor") == original, "The value did not change");
        return $"bShowMouseCursor is {original}";
    }

    private static string TestNumbers()
    {
        RequireEqual(5, Math.Call<int>("Add_IntInt", 2, 3));
        RequireEqual(2.5, Math.Call<double>("Divide_DoubleDouble", 5.0, 2.0));
        return "2 + 3 = 5, 5 / 2 = 2.5";
    }

    private static string TestStrings()
    {
        var text = Strings.Call<string>("Concat_StrStr", "Grüße an ", "inZOI 인조이");
        RequireEqual("Grüße an inZOI 인조이", text);
        return text;
    }

    private static string TestNamesAndTexts()
    {
        RequireEqual("DotNetName", Strings.Call<string>("Conv_StringToName", "DotNetName"));
        RequireEqual("DotNetText", FindDefault("KismetTextLibrary").Call<string>("Conv_StringToText", "DotNetText"));
        return "Both survive a round trip";
    }

    private static string TestStructures()
    {
        var vector = Math.Call<UnrealStruct>("MakeVector", 1.0, 2.0, 3.0);
        RequireEqual(2.0, vector.Get<double>("Y"));
        vector.Set("Y", 20.0);
        var x = new Ref<double>();
        var y = new Ref<double>();
        var z = new Ref<double>();
        Math.Call("BreakVector", vector, x, y, z);
        RequireEqual((1.0, 20.0, 3.0), (x.Value, y.Value, z.Value));
        return $"({x.Value}, {y.Value}, {z.Value})";
    }

    private static string TestStringArrays()
    {
        var parts = Strings.Call<string[]>("ParseIntoArray", "a,b,c", ",", true);
        RequireEqual("a|b|c", string.Join('|', parts));
        RequireEqual("a-b-c", Strings.Call<string>("JoinStringArray", (object)parts, "-"));
        return "Split and joined 3 strings";
    }

    private static string TestCharacters()
    {
        var characters = UObject.FindAll("Character");
        var classes = characters.GroupBy(character => character.Class.Name).Select(group => $"{group.Key} x{group.Count()}");
        return $"{characters.Count}: {string.Join(", ", classes.Take(10))}";
    }

    private static async Task<string> TestGameThreadAsync()
    {
        await Task.Run(() => Require(!GameThread.IsCurrent, "Task.Run used the game thread"));
        await Task.Delay(10);
        Require(GameThread.IsCurrent, "The continuation left the game thread");
        return "Continuations return to the game thread";
    }

    private async Task<string> TestNativeHookAsync()
    {
        var description = "";
        using var hook = mod.Hooks.Register(
            $"{MathLibrary}:Add_IntInt",
            context =>
            {
                description = context.Describe();
                context.SetArgument("A", 10);
            },
            context => context.SetReturnValue(context.GetReturnValue<int>() + 1));
        await Task.Delay(ActivationDelay);
        RequireEqual(14, Math.Call<int>("Add_IntInt", 2, 3));
        return description;
    }

    private async Task<string> TestNativeSkipAsync()
    {
        using var hook = mod.Hooks.Before($"{MathLibrary}:Add_IntInt", context =>
        {
            context.SkipOriginal();
            context.SetReturnValue(99);
        });
        await Task.Delay(ActivationDelay);
        RequireEqual(99, Math.Call<int>("Add_IntInt", 2, 3));
        return "Returned 99 instead of 5";
    }

    private async Task<string> TestRemovedHookAsync()
    {
        await Task.Delay(ActivationDelay);
        RequireEqual(5, Math.Call<int>("Add_IntInt", 2, 3));
        return "The original result is back";
    }

    private async Task<string> TestObjectWatcherAsync()
    {
        var created = new List<UObject>();
        using var watch = mod.Objects.OnCreated("/Script/Engine.SaveGame", created.Add);
        await Task.Delay(ActivationDelay);
        var type = Find("/Script/Engine.SaveGame");
        var instance = UObject.Construct(type, Find("/Engine/Transient"));
        await Task.Delay(ActivationDelay);
        Require(created.Contains(instance), $"{instance.FullName} was not reported");
        return instance.FullName;
    }

    private async Task<string> TestMulticastDelegateAsync()
    {
        const string propertyName = "OnDestroyed";
        var destroyed = new List<string>();
        var first = SpawnActor();
        var second = SpawnActor();
        mod.Delegates.Bind(first, propertyName, context => destroyed.Add(context.GetArgument<UObject>("DestroyedActor").Name));
        mod.Delegates.Bind(second, propertyName, context => destroyed.Add(context.Describe())).Dispose();
        var name = first.Name;
        first.Call("K2_DestroyActor");
        second.Call("K2_DestroyActor");
        await Task.Delay(ActivationDelay);
        RequireEqual(name, string.Join('|', destroyed));
        return $"{name} reported its destruction, the removed binding stayed silent";
    }

    private static UObject SpawnActor()
    {
        const string functionName = "BeginDeferredActorSpawnFromClass";
        var library = FindDefault("GameplayStatics");
        var unitScale = Math.Call<UnrealStruct>("MakeVector", 1.0, 1.0, 1.0);
        var location = UnrealStruct.New("/Script/CoreUObject.Vector");
        var rotation = UnrealStruct.New("/Script/CoreUObject.Rotator");
        var transform = Math.Call<UnrealStruct>("MakeTransform", location, rotation, unitScale);
        var parameterCount = Reflector.Describe(Find($"/Script/Engine.GameplayStatics:{functionName}")).Properties!.Count(property => property.Name != "ReturnValue");
        object?[] arguments = [FindController(), Find("/Script/Engine.TargetPoint"), transform, 1, null, 1];
        return library.Call<UObject>(functionName, arguments[..parameterCount]);
    }

    private async Task<string> TestScriptHookAsync()
    {
        const string functionName = "UserConstructionScript";
        var (actor, path) = FindScriptFunction(functionName);
        var calls = 0;
        using var hook = mod.Hooks.Before(path, context =>
        {
            if (context.Object.Equals(actor))
            {
                calls++;
                context.SkipOriginal();
            }
        });
        await Task.Delay(ActivationDelay);
        RequireEqual(HookState.Active, hook.State);
        actor.Call(functionName);
        RequireEqual(1, calls);
        return path;
    }

    private async Task<string> TestHotReloadAsync()
    {
        var assembly = Path.Combine(mod.Directory, "..", "HelloWorld", "HelloWorld.dll");
        if (!File.Exists(assembly))
        {
            throw new TestSkippedException("HelloWorld is not installed");
        }

        File.SetLastWriteTimeUtc(assembly, DateTime.UtcNow);
        await Task.Delay(TimeSpan.FromSeconds(4));
        return "HelloWorld was touched, the log must show Goodbye and Hello";
    }

    private static string TestArray((UnrealStruct Owner, PropertyDescription Property) target)
    {
        var (owner, property) = target;
        var (first, second) = GetSamples(property.Type.Element!);
        var values = owner.Get<UnrealArray<object?>>(property.Name);
        values.Clear();
        values.Add(first);
        values.Insert(0, second);
        RequireEqual(2, values.Count);
        RequireEqual(second, values[0]);
        values.RemoveAt(0);
        RequireEqual(first, values[0]);
        owner.Set(property.Name, new[] { first, second, first });
        RequireEqual(3, values.Count);
        values.Clear();
        return $"{owner.StructPath}.{property.Name}";
    }

    private static string TestMap((UnrealStruct Owner, PropertyDescription Property) target)
    {
        var (owner, property) = target;
        var (firstKey, secondKey) = GetSamples(property.Type.Element!);
        var (firstValue, secondValue) = GetSamples(property.Type.Value!);
        var map = owner.Get<UnrealMap<object, object?>>(property.Name);
        map.Clear();
        map[firstKey] = firstValue;
        map[secondKey] = secondValue;
        RequireEqual(2, map.Count);
        RequireEqual(firstValue, map[firstKey]);
        RequireEqual(secondValue, map[secondKey]);
        map[firstKey] = secondValue;
        RequireEqual(2, map.Count);
        RequireEqual(secondValue, map[firstKey]);
        Require(map.Remove(firstKey) && !map.ContainsKey(firstKey), "The key was not removed");
        RequireEqual(secondKey, map.Single().Key);
        for (var index = 0; index < 50; index++)
        {
            map[secondKey] = firstValue;
        }

        RequireEqual(1, map.Count);
        map.Clear();
        RequireEqual(0, map.Count);
        return $"{owner.StructPath}.{property.Name}";
    }

    private static string TestSet((UnrealStruct Owner, PropertyDescription Property) target)
    {
        var (owner, property) = target;
        var (first, second) = GetSamples(property.Type.Element!);
        var set = owner.Get<UnrealSet<object>>(property.Name);
        set.Clear();
        set.Add(first);
        set.Add(first);
        set.Add(second);
        RequireEqual(2, set.Count);
        Require(set.Contains(first) && set.Remove(first) && !set.Contains(first), "The value was not removed");
        RequireEqual(second, set.Single());
        set.Clear();
        return $"{owner.StructPath}.{property.Name}";
    }

    private string TestSoftReference()
    {
        const string path = "/Engine/EngineMaterials/DefaultMaterial.DefaultMaterial";
        var (owner, property) = FindProperty("SoftObjectProperty");
        owner.Set(property.Name, path);
        var stored = owner.Get<string>(property.Name);
        Require(stored.Contains(path, StringComparison.Ordinal), $"Read '{stored}'");
        return stored;
    }

    private (UnrealStruct Owner, PropertyDescription Property) FindProperty(string typeName)
    {
        foreach (var structure in _structures)
        {
            var property = structure.Properties?.Find(candidate =>
                candidate.Type.Name == typeName
                && candidate.Dimension <= 1
                && (candidate.Type.Element is null || HasSamples(candidate.Type.Element))
                && (candidate.Type.Value is null || HasSamples(candidate.Type.Value)));
            if (property is not null)
            {
                return (UnrealStruct.New(structure.Path), property);
            }
        }

        throw new TestSkippedException($"No structure has a suitable {typeName}");
    }

    private static (UObject Actor, string Path) FindScriptFunction(string functionName)
    {
        foreach (var actor in UObject.FindAll("Actor").DistinctBy(actor => actor.Class.Path))
        {
            for (var type = actor.Class; type is not null && !type.Path.StartsWith("/Script/", StringComparison.Ordinal); type = Reflector.GetSuper(type))
            {
                var function = Reflector.GetFunctions(type).FirstOrDefault(candidate => candidate.Name == functionName);
                if (function is not null && (Reflector.Describe(function).Flags & NativeFunction) == 0)
                {
                    return (actor, function.Path);
                }
            }
        }

        throw new TestSkippedException($"No actor has a script function named {functionName}");
    }

    private static bool HasSamples(PropertyTypeDescription type) => type.Name is "StrProperty" or "NameProperty" or "IntProperty" or "FloatProperty";

    private static (object First, object Second) GetSamples(PropertyTypeDescription type) => type.Name switch
    {
        "IntProperty" => (11, 22),
        "FloatProperty" => (1.5F, 2.5F),
        _ => ("DotNetFirst", "DotNetSecond")
    };

    private static UObject FindController() => UObject.FindFirst("PlayerController") ?? throw new TestSkippedException("No player controller exists");

    private static UObject FindDefault(string library) => Find($"/Script/Engine.Default__{library}");

    private static UObject Find(string path) => UObject.Find(path) ?? throw new InvalidOperationException($"{path} was not found");

    private static void RequireEqual<T>(T expected, T actual) =>
        Require(EqualityComparer<T>.Default.Equals(expected, actual), $"Expected {expected} but got {actual}");

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private Task RunAsync(string name, Func<string> test) => report.RunAsync(name, () => Task.FromResult(test()));
}
