# UE4SS.NET

C# mods for Unreal Engine games, running on CoreCLR inside a regular UE4SS C++ mod. UE4SS itself stays unmodified.

## Layout

- `native`: the UE4SS mod `DotNetHost`, which starts .NET and exposes Unreal through a C ABI
- `managed/UE4SS.NET`: the public API, the mod loader and the hook dispatcher
- `samples/InZoi.Api`: a game specific API built on top of UE4SS.NET
- `samples/HelloInZoi`: a mod that uses this API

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
- A before hook can change arguments but cannot skip the original function.

## Mods

A mod is a folder in `ue4ss/Mods/DotNetHost/mods` with a `mod.json`:

```json
{ "name": "HelloInZoi", "assembly": "HelloInZoi.dll", "dependencies": ["InZoi.Api"] }
```

Mods reload when their assembly changes. Reloading a dependency also reloads the mods that use it.

## Building on Linux

`RE-UE4SS` must be checked out next to this repository. `XWIN_DIR` points to an xwin SDK.

```bash
cmake --preset linux-cross
cmake --build --preset linux-cross
tools/package.sh
dotnet test managed/UE4SS.NET.Tests
```

The package is created in `artifacts/package`. Copy its content next to the shipping executable. Proton needs the launch option `WINEDLLOVERRIDES="dwmapi=n,b" %command%`.
