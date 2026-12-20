namespace UE4SS.Runtime;

internal sealed class ModManager(string modsDirectory)
{
    private static readonly TimeSpan ChangeCheckInterval = TimeSpan.FromSeconds(1);

    private readonly List<LoadedMod> _loadOrder = [];
    private readonly Dictionary<string, DateTime> _loadedVersions = [];
    private readonly Dictionary<string, DateTime> _observedVersions = [];
    private readonly HashSet<string> _knownManifests = [];
    private readonly HashSet<string> _newManifests = [];
    private Dictionary<string, (ModManifest Manifest, string Directory)> _available = [];
    private long _lastChangeCheck;

    public IReadOnlyList<string> LoadedMods => [.. _loadOrder.Select(mod => mod.Manifest.Name)];

    public void LoadAll()
    {
        Discover();
        LoadMissing();
        _lastChangeCheck = TimeProvider.System.GetTimestamp();
        Log.Runtime.Info($"{_loadOrder.Count} of {_available.Count} C# mods loaded");
    }

    public void Tick(float deltaSeconds)
    {
        foreach (var mod in _loadOrder)
        {
            mod.Tick(deltaSeconds);
        }

        if (TimeProvider.System.GetElapsedTime(_lastChangeCheck) >= ChangeCheckInterval)
        {
            _lastChangeCheck = TimeProvider.System.GetTimestamp();
            ReloadChanged();
            LoadAdded();
        }
    }

    public void Reload(params IReadOnlyCollection<string> names)
    {
        var affected = new HashSet<string>(names);
        foreach (var mod in _loadOrder.Where(mod => mod.Manifest.Dependencies?.Any(affected.Contains) == true))
        {
            affected.Add(mod.Manifest.Name);
        }

        UnloadWhere(mod => affected.Contains(mod.Manifest.Name));
        Discover();
        LoadMissing();
    }

    public void UnloadAll() => UnloadWhere(_ => true);

    private void Discover()
    {
        _available = [];
        _knownManifests.Clear();
        if (!Directory.Exists(modsDirectory))
        {
            return;
        }

        foreach (var directory in Directory.EnumerateDirectories(modsDirectory).Order(StringComparer.Ordinal))
        {
            var manifestPath = Path.Combine(directory, ModManifest.FileName);
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            _knownManifests.Add(manifestPath);
            try
            {
                var manifest = ModManifest.Read(manifestPath);
                if (manifest.Enabled && !_available.TryAdd(manifest.Name, (manifest, directory)))
                {
                    Log.Runtime.Error($"The mod name {manifest.Name} is used more than once");
                }
            }
            catch (Exception exception)
            {
                Log.Runtime.Error($"{manifestPath} is invalid", exception);
            }
        }
    }

    private void LoadMissing()
    {
        var attempted = new HashSet<string>(LoadedMods);
        foreach (var name in _available.Keys)
        {
            LoadWithDependencies(name, attempted);
        }
    }

    private LoadedMod? LoadWithDependencies(string name, HashSet<string> attempted)
    {
        if (!attempted.Add(name) || !_available.TryGetValue(name, out var candidate))
        {
            return _loadOrder.Find(mod => mod.Manifest.Name == name);
        }

        var (manifest, directory) = candidate;
        _loadedVersions[name] = _observedVersions[name] = GetVersion(name);
        var dependencies = new List<ModLoadContext>();
        foreach (var dependencyName in manifest.Dependencies ?? [])
        {
            if (LoadWithDependencies(dependencyName, attempted) is not { } dependency)
            {
                Log.Runtime.Error($"{name} was not loaded because {dependencyName} is missing, failed or depends on {name}");
                return null;
            }

            dependencies.Add(dependency.Context);
        }

        try
        {
            var mod = LoadedMod.Load(manifest, directory, dependencies);
            _loadOrder.Add(mod);
            Log.Runtime.Info($"Loaded {name}");
            return mod;
        }
        catch (Exception exception)
        {
            Log.Runtime.Error($"Loading {name} failed", exception);
            return null;
        }
    }

    private void ReloadChanged()
    {
        var changed = new List<string>();
        foreach (var name in _available.Keys)
        {
            var version = GetVersion(name);
            var isStable = version == _observedVersions.GetValueOrDefault(name);
            _observedVersions[name] = version;
            if (isStable && version != default && version != _loadedVersions.GetValueOrDefault(name))
            {
                changed.Add(name);
            }
        }

        if (changed.Count > 0)
        {
            Log.Runtime.Info($"Reloading {string.Join(", ", changed)}");
            Reload(changed);
        }
    }

    private void LoadAdded()
    {
        var added = Directory.Exists(modsDirectory)
            ? Directory.EnumerateDirectories(modsDirectory)
                .Select(directory => Path.Combine(directory, ModManifest.FileName))
                .Where(path => !_knownManifests.Contains(path) && File.Exists(path))
                .ToArray()
            : [];
        var isStable = added.Length > 0 && _newManifests.SetEquals(added);
        _newManifests.Clear();
        if (isStable)
        {
            Discover();
            LoadMissing();
            return;
        }

        _newManifests.UnionWith(added);
    }

    private void UnloadWhere(Predicate<LoadedMod> predicate)
    {
        for (var index = _loadOrder.Count - 1; index >= 0; index--)
        {
            var mod = _loadOrder[index];
            if (!predicate(mod))
            {
                continue;
            }

            _loadOrder.RemoveAt(index);
            mod.Unload();
            Log.Runtime.Info($"Unloaded {mod.Manifest.Name}");
        }
    }

    private DateTime GetVersion(string name)
    {
        var (manifest, directory) = _available[name];
        var path = Path.Combine(directory, manifest.Assembly);
        return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
    }
}
