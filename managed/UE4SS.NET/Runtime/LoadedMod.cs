using System.Reflection;

namespace UE4SS.Runtime;

internal sealed class LoadedMod
{
    private readonly List<Mod> _instances = [];

    private LoadedMod(ModManifest manifest, ModLoadContext context)
    {
        Manifest = manifest;
        Context = context;
    }

    public ModManifest Manifest { get; }

    public ModLoadContext Context { get; }

    public static LoadedMod Load(ModManifest manifest, string directory, IReadOnlyList<ModLoadContext> dependencies)
    {
        var context = new ModLoadContext(manifest.Name, Path.Combine(directory, manifest.Assembly), dependencies);
        var mod = new LoadedMod(manifest, context);
        try
        {
            foreach (var type in context.LoadMain().GetTypes().Where(type => type.IsAssignableTo(typeof(Mod)) && !type.IsAbstract))
            {
                var instance = CreateInstance(type);
                mod._instances.Add(instance);
                instance.Load(manifest.Name, directory);
            }

            return mod;
        }
        catch
        {
            mod.Unload();
            throw;
        }
    }

    public void Tick(float deltaSeconds)
    {
        foreach (var instance in _instances)
        {
            try
            {
                instance.Tick(deltaSeconds);
            }
            catch (Exception exception)
            {
                instance.Log.Error("OnTick failed", exception);
            }
        }
    }

    public void Unload()
    {
        for (var index = _instances.Count - 1; index >= 0; index--)
        {
            _instances[index].Unload();
        }

        _instances.Clear();
        Context.Unload();
    }

    private static Mod CreateInstance(Type type)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DoNotWrapExceptions;
        return (Mod)Activator.CreateInstance(type, flags, null, null, null)!;
    }
}
