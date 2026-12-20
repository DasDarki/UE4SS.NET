using System.Diagnostics;
using UE4SS;
using UE4SS.Hooks;
using UE4SS.Input;
using UE4SS.Objects;
using UE4SS.Reflection;

namespace DeveloperTools;

public sealed class DeveloperToolsMod : Mod
{
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(10);

    private bool _started;

    protected override void OnLoad()
    {
        Keyboard.Bind(Key.F6, KeyModifiers.Control | KeyModifiers.Shift, RunTests);
        Keyboard.Bind(Key.F7, KeyModifiers.Control | KeyModifiers.Shift, WriteDump);
        Hooks.After("/Script/Engine.PlayerController:ClientRestart", OnPlayerRestarted);
    }

    private void OnPlayerRestarted(HookContext context)
    {
        var className = context.Object.Class.Name;
        if (_started || className == "PlayerController" || className.Contains("Lobby", StringComparison.Ordinal))
        {
            return;
        }

        _started = true;
        Log.Info($"Automatic tests start in {StartDelay.TotalSeconds} seconds");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            await Task.Delay(StartDelay, Unloading);
            await RunTestsAsync(CaptureTypes());
        }
        catch (OperationCanceledException)
        {
            Log.Info("Automatic tests were cancelled");
        }
        catch (Exception exception)
        {
            Log.Error("Automatic tests failed", exception);
        }
    }

    private async void RunTests() => await RunTestsAsync(Reflector.Capture());

    private async Task RunTestsAsync(TypeDump types)
    {
        using var report = new TestReport(GetOutputPath("selftest.txt"), Log);
        await new SelfTest(this, report, types).RunAsync();
    }

    private void WriteDump() => CaptureTypes();

    private TypeDump CaptureTypes()
    {
        var path = GetOutputPath("types.json");
        var watch = Stopwatch.StartNew();
        var dump = Reflector.Capture();
        Log.Info($"Captured {dump.Types.Count} types in {watch.ElapsedMilliseconds} ms");
        _ = Task.Run(() => SaveDump(dump, path));
        return dump;
    }

    private void SaveDump(TypeDump dump, string path)
    {
        try
        {
            dump.Write(path);
            Log.Info($"Types written to {path}");
        }
        catch (Exception exception)
        {
            Log.Error("Writing the types failed", exception);
        }
    }

    private string GetOutputPath(string fileName)
    {
        var directory = System.IO.Directory.CreateDirectory(Path.Combine(Directory, "output"));
        return Path.Combine(directory.FullName, fileName);
    }
}
