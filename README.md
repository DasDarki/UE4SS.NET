# UE4SS.NET

C# mods for Unreal Engine games, running on CoreCLR inside a regular UE4SS C++ mod. UE4SS itself stays unmodified.

## Layout

- `native`: the UE4SS mod `DotNetHost`, which starts .NET and exposes Unreal through a C ABI
- `managed/UE4SS.NET`: the public API, the mod loader and the hook dispatcher
- `samples/GameApi`: a game specific API built on top of UE4SS.NET
- `samples/HelloWorld`: a mod that uses this API
- `samples/DeveloperTools`: self tests that run inside the game and the type dump
- `tools/UE4SS.NET.Generator`: turns a type dump into C# classes

## Hooks

Every hook goes through `IHookRegistry`. A game API receives the registry of the mod that uses it, so all hooks disappear when that mod unloads.

```csharp
IHook hook = mod.Hooks.Register(
    "/Script/Engine.PlayerController:ClientRestart",
    before: context => { },
    after: context => { });

hook.Dispose();
```

`[Hook]` on a method is a shortcut that calls the same registry. `RegisterAttributed` applies it to any object.

- Registration takes effect on the next tick. Functions that are not loaded yet are retried every second.
- `HookContext` is only valid during the callback.
- A hook runs on the thread that calls the function. The log names a hook once when that is not the game thread. Reading and changing arguments works there, everything else belongs into `GameThread.Post`.
- UFunction hooks only see calls that go through Unreal reflection, not direct C++ calls.
- `SkipOriginal` in a before hook prevents the original function. `SetReturnValue` then provides the result.
- `Describe` returns the call with all arguments as text, which helps when exploring a game.

## Objects and values

```csharp
UObject controller = UObject.FindFirst("PlayerController")!;
bool visible = controller.Get<bool>("bShowMouseCursor");
controller.Set("bShowMouseCursor", !visible);

UObject math = UObject.Find("/Script/Engine.Default__KismetMathLibrary")!;
UnrealStruct vector = math.Call<UnrealStruct>("MakeVector", 1.0, 2.0, 3.0);
var x = new Ref<double>();
math.Call("BreakVector", vector, x, new Ref<double>(), new Ref<double>());
```

- `UnrealArray<T>`, `UnrealSet<T>`, `UnrealMap<TKey, TValue>` and `UnrealStruct` are live views of game memory. `T[]` and `Dictionary<TKey, TValue>` are copies.
- Views throw `StaleObjectException` when their object is gone. Views of hook arguments end with the callback, `Copy` keeps a struct.
- Copies do not keep the Unreal objects inside them alive.
- Pass an array as a single argument with a cast: `Call("Name", (object)array)`.
- Reflection does not know the fields that native code writes. Check the size of a structure before you pass `NativeCode.GetAddress` to a native function.
- `ImportText` hands the text to Unreal without validation. Only use it with text in the format of `ExportText`.

`Mod.Objects.OnCreated` reports new objects of a class on the next tick. `Mod.Keyboard.Bind` registers key bindings. Both end when the mod unloads.

## Delegates

`Mod.Delegates.Bind` listens to a delegate property of an object, for example the click event of a button:

```csharp
IDisposable binding = mod.Delegates.Bind(actor, "OnDestroyed", context =>
{
    UObject destroyed = context.GetArgument<UObject>("DestroyedActor");
});
```

- Multicast, sparse and single delegates work. Binding a single delegate replaces its current target.
- A binding ends when it is disposed, when its mod unloads or when the object is gone.
- `SetArgument` and `SetReturnValue` change what the caller gets back.
- Bindings need a game instance and the game thread. Delegates cannot be passed as function arguments.

## Native code

`UE4SS.Interop` reaches functions that Unreal does not expose through reflection:

- `NativeCode.FindFunction` finds a function of the game by a byte pattern, `NativeCode.GetCallTarget` follows a direct call.
- `NativeCallback` passes a managed delegate to a parameter of the type `TFunction`.
- `NativeObject` is an object with virtual methods that native code can call.
- `NativeMethodTable` replaces virtual methods of a single object until it is disposed.
- `NativeArray` appends structs to a `TArray` that native code passes by address.
- `UnrealName` converts between text and `FName`.

These calls are not checked. A wrong signature crashes the game, and native code may call back on any thread.

## Mods

A mod is a folder in `ue4ss/Mods/DotNetHost/mods` with a `mod.json`:

```json
{ "name": "HelloWorld", "assembly": "HelloWorld.dll", "dependencies": ["GameApi"] }
```

Mods reload when their assembly changes. Reloading a dependency also reloads the mods that use it.

## Generated types

`DeveloperTools` writes `output/types.json` 10 seconds after a level with a player has loaded, or when Ctrl+Shift+F7 is pressed. Ctrl+Shift+F6 repeats the self tests, their result is in `output/selftest.txt`.

The generator needs a configuration. Paths are relative to it, a package includes everything that its types refer to:

```json
{ "dump": "types.json", "output": "Generated", "namespace": "MyGame.Sdk", "packages": ["/Script/Engine", "/Script/MyGame"] }
```

```bash
dotnet run --project tools/UE4SS.NET.Generator -- sdk.json
```

## Building on Linux

`RE-UE4SS` must be checked out next to this repository. `XWIN_DIR` points to an xwin SDK.

```bash
cmake --preset linux-cross
cmake --build --preset linux-cross
tools/package.sh
dotnet test managed/UE4SS.NET.Tests
```

The package is created in `artifacts/package`. Copy its content next to the shipping executable. Proton needs the launch option `WINEDLLOVERRIDES="dwmapi=n,b" %command%`.

## Package

```xml
<PackageReference Include="UE4SS.NET" Version="VERSION" ExcludeAssets="runtime" />
```

`ExcludeAssets` keeps the assembly out of the mod folder, because the game already has it loaded. A tag such as `v1.2.3` publishes that version to NuGet.

## License

[MIT](LICENSE)
