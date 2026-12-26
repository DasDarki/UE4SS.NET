using UE4SS.Delegates;
using UE4SS.Hooks;
using UE4SS.Input;
using UE4SS.Objects;

namespace UE4SS;

public abstract class Mod
{
    private readonly CancellationTokenSource _unloading = new();
    private readonly Stack<IDisposable> _ownedResources = new();
    private string? _name;
    private string? _directory;
    private Log? _log;
    private HookRegistry? _hooks;
    private ObjectWatcher? _objects;
    private Keyboard? _keyboard;
    private DelegateRegistry? _delegates;

    public string Name => _name ?? throw NotAttached();

    public string Directory => _directory ?? throw NotAttached();

    public Log Log => _log ?? throw NotAttached();

    public IHookRegistry Hooks => _hooks ?? throw NotAttached();

    public IObjectWatcher Objects => _objects ?? throw NotAttached();

    public IKeyboard Keyboard => _keyboard ?? throw NotAttached();

    public IDelegateRegistry Delegates => _delegates ?? throw NotAttached();

    public CancellationToken Unloading => _unloading.Token;

    public T Own<T>(T resource) where T : IDisposable
    {
        _ownedResources.Push(resource);
        return resource;
    }

    protected virtual void OnLoad()
    {
    }

    protected virtual void OnTick(float deltaSeconds)
    {
    }

    protected virtual void OnUnload()
    {
    }

    internal void Load(string name, string directory)
    {
        _name = name;
        _directory = directory;
        _log = new Log(name);
        _hooks = new HookRegistry(_log);
        _objects = new ObjectWatcher(_log);
        _keyboard = new Keyboard(_log);
        _delegates = new DelegateRegistry(_log);
        _hooks.RegisterAttributed(this);
        OnLoad();
    }

    internal void Tick(float deltaSeconds) => OnTick(deltaSeconds);

    internal void Unload()
    {
        RunCleanup(_unloading.Cancel);
        RunCleanup(OnUnload);
        while (_ownedResources.TryPop(out var resource))
        {
            RunCleanup(resource.Dispose);
        }

        _hooks?.Dispose();
        _objects?.Dispose();
        _keyboard?.Dispose();
        _delegates?.Dispose();
    }

    private void RunCleanup(Action cleanup)
    {
        try
        {
            cleanup();
        }
        catch (Exception exception)
        {
            Log.Error("Cleanup failed", exception);
        }
    }

    private static InvalidOperationException NotAttached() =>
        new("The mod is not loaded yet. Use OnLoad instead of the constructor.");
}
