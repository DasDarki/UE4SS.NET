namespace UE4SS.Objects;

internal sealed class ObjectWatcher(Log log) : IObjectWatcher, IDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<ObjectWatch> _watches = [];
    private bool _disposed;

    public IDisposable OnCreated(string classPath, Action<UObject> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(classPath);
        ArgumentNullException.ThrowIfNull(handler);
        var watch = new ObjectWatch(classPath, handler, log, Forget);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _watches.Add(watch);
        }

        ObjectWatchDispatcher.Add(watch);
        return watch;
    }

    public void Dispose()
    {
        ObjectWatch[] watches;
        lock (_gate)
        {
            _disposed = true;
            watches = [.. _watches];
        }

        foreach (var watch in watches)
        {
            watch.Dispose();
        }
    }

    private void Forget(ObjectWatch watch)
    {
        lock (_gate)
        {
            _watches.Remove(watch);
        }
    }
}

internal sealed class ObjectWatch(string classPath, Action<UObject> handler, Log log, Action<ObjectWatch> disposed) : IDisposable
{
    private Action<UObject>? _handler = handler;

    public string ClassPath { get; } = classPath;

    public long Token { get; set; }

    public bool IsDisposed => _handler is null;

    public void Invoke(UObject instance)
    {
        try
        {
            _handler?.Invoke(instance);
        }
        catch (Exception exception)
        {
            log.Error($"Handling a new {ClassPath} failed", exception);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _handler, null) is null)
        {
            return;
        }

        ObjectWatchDispatcher.Remove(this);
        disposed(this);
    }
}
