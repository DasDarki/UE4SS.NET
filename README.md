# UE4SS.NET

C# mods for Unreal Engine games, running on CoreCLR inside a regular UE4SS C++ mod. UE4SS itself stays unmodified.

## Layout

- `native`: the UE4SS mod `DotNetHost`, which starts .NET and exposes Unreal through a C ABI
- `managed/UE4SS.NET`: the public API, the mod loader and the hook dispatcher
- `samples/InZoi.Api`: a game specific API built on top of UE4SS.NET
- `samples/HelloInZoi`: a mod that uses this API
- `samples/DeveloperTools`: self tests that run inside the game and the type dump
- `samples/InZoi.Sdk`: configuration for the generated inZOI types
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
- `ImportText` hands the text to Unreal without validation. Only use it with text in the format of `ExportText`.
- Delegates cannot be bound yet.

`Mod.Objects.OnCreated` reports new objects of a class on the next tick. `Mod.Keyboard.Bind` registers key bindings. Both end when the mod unloads.

## Mods

A mod is a folder in `ue4ss/Mods/DotNetHost/mods` with a `mod.json`:

```json
{ "name": "HelloInZoi", "assembly": "HelloInZoi.dll", "dependencies": ["InZoi.Api"] }
```

Mods reload when their assembly changes. Reloading a dependency also reloads the mods that use it.

## Generated types

`DeveloperTools` writes `output/types.json` 10 seconds after a level with a player has loaded, or when Ctrl+F7 is pressed. Ctrl+F6 repeats the self tests, their result is in `output/selftest.txt`.

```bash
cp <game>/ue4ss/Mods/DotNetHost/mods/DeveloperTools/output/types.json samples/InZoi.Sdk/
dotnet run --project tools/UE4SS.NET.Generator -- samples/InZoi.Sdk/sdk.json
tools/package.sh
```

The package contains `InZoi.Sdk` as soon as its types are generated. The dump and the generated files are not part of the repository.

## Building on Linux

`RE-UE4SS` must be checked out next to this repository. `XWIN_DIR` points to an xwin SDK.

```bash
cmake --preset linux-cross
cmake --build --preset linux-cross
tools/package.sh
dotnet test managed/UE4SS.NET.Tests
```

The package is created in `artifacts/package`. Copy its content next to the shipping executable. Proton needs the launch option `WINEDLLOVERRIDES="dwmapi=n,b" %command%`.
