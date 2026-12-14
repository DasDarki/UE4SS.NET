using System.Reflection;
using System.Runtime.Loader;

namespace UE4SS.Runtime;

internal sealed class ModLoadContext(string name, string assemblyPath, IReadOnlyList<ModLoadContext> dependencies)
    : AssemblyLoadContext(name, isCollectible: true)
{
    private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);
    private readonly string _assemblyName = Path.GetFileNameWithoutExtension(assemblyPath);

    public Assembly LoadMain() => LoadFromAssemblyName(new AssemblyName(_assemblyName));

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var hostAssembly = typeof(Mod).Assembly;
        if (assemblyName.Name == hostAssembly.GetName().Name)
        {
            return hostAssembly;
        }

        if (assemblyName.Name == _assemblyName)
        {
            return LoadWithoutLock(assemblyPath);
        }

        foreach (var dependency in dependencies)
        {
            if (dependency.FindShared(assemblyName) is { } shared)
            {
                return shared;
            }
        }

        return _resolver.ResolveAssemblyToPath(assemblyName) is { } path ? LoadWithoutLock(path) : null;
    }

    protected override nint LoadUnmanagedDll(string unmanagedDllName) =>
        _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path ? LoadUnmanagedDllFromPath(path) : 0;

    private Assembly? FindShared(AssemblyName requested)
    {
        if (requested.Name == _assemblyName || _resolver.ResolveAssemblyToPath(requested) is not null)
        {
            return LoadFromAssemblyName(requested);
        }

        return dependencies.Select(dependency => dependency.FindShared(requested)).FirstOrDefault(assembly => assembly is not null);
    }

    private Assembly LoadWithoutLock(string path)
    {
        using var assembly = new MemoryStream(File.ReadAllBytes(path));
        var symbolsPath = Path.ChangeExtension(path, ".pdb");
        if (!File.Exists(symbolsPath))
        {
            return LoadFromStream(assembly);
        }

        using var symbols = new MemoryStream(File.ReadAllBytes(symbolsPath));
        return LoadFromStream(assembly, symbols);
    }
}
