using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using UE4SS.Runtime;
using Xunit;

namespace UE4SS.Tests;

public sealed class ModManagerTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("ue4ss-net-").FullName;

    public ModManagerTests()
    {
        FakeEngine.Reset();
        foreach (var sample in new[] { "InZoi.Api", "HelloInZoi" })
        {
            var target = Directory.CreateDirectory(Path.Combine(_directory, sample)).FullName;
            foreach (var file in Directory.EnumerateFiles(FindSample(sample)))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }
        }
    }

    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public void LoadsDependenciesFirst()
    {
        var manager = new ModManager(_directory);
        manager.LoadAll();

        Assert.Equal(["InZoi.Api", "HelloInZoi"], manager.LoadedMods);
        Assert.Contains("1:[HelloInZoi] Hello from C#", FakeEngine.Messages);
        manager.UnloadAll();
    }

    [Fact]
    public void ReloadingAnApiReloadsItsDependents()
    {
        var manager = new ModManager(_directory);
        manager.LoadAll();
        manager.Reload("InZoi.Api");

        Assert.Equal(["InZoi.Api", "HelloInZoi"], manager.LoadedMods);
        Assert.Equal(2, FakeEngine.Messages.Count(message => message.EndsWith("Hello from C#")));
        Assert.Equal(1, FakeEngine.Messages.Count(message => message.EndsWith("Goodbye from C#")));
        manager.UnloadAll();
    }

    [Fact]
    public void ReportsMissingDependencies()
    {
        Directory.Delete(Path.Combine(_directory, "InZoi.Api"), true);
        var manager = new ModManager(_directory);
        manager.LoadAll();

        Assert.Empty(manager.LoadedMods);
        Assert.Contains(FakeEngine.Messages, message => message.Contains("InZoi.Api is missing"));
    }

    [Fact]
    public void UnloadedModsAreCollected()
    {
        var contexts = LoadAndUnload();
        for (var attempt = 0; attempt < 20 && contexts.Any(context => context.IsAlive); attempt++)
        {
            Hooks.HookDispatcher.ApplyPendingChanges();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.All(contexts, context => Assert.False(context.IsAlive));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference[] LoadAndUnload()
    {
        var manager = new ModManager(_directory);
        var existing = AssemblyLoadContext.All.ToHashSet();
        manager.LoadAll();
        var contexts = AssemblyLoadContext.All.Where(context => !existing.Contains(context)).Select(context => new WeakReference(context)).ToArray();
        Assert.Equal(2, contexts.Length);
        manager.UnloadAll();
        return contexts;
    }

    private static string FindSample(string name)
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        return Path.Combine(root, "samples", name, "bin", configuration, "net10.0");
    }
}
