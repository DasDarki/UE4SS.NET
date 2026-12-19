namespace UE4SS.Input;

internal sealed class Keyboard(Log log) : IKeyboard, IDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<KeyBinding> _bindings = [];
    private bool _disposed;

    public IDisposable Bind(Key key, KeyModifiers modifiers, Action handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var binding = new KeyBinding(key, modifiers, handler, log, Forget);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _bindings.Add(binding);
        }

        KeyboardDispatcher.Add(binding);
        return binding;
    }

    public void Dispose()
    {
        KeyBinding[] bindings;
        lock (_gate)
        {
            _disposed = true;
            bindings = [.. _bindings];
        }

        foreach (var binding in bindings)
        {
            binding.Dispose();
        }
    }

    private void Forget(KeyBinding binding)
    {
        lock (_gate)
        {
            _bindings.Remove(binding);
        }
    }
}

internal sealed class KeyBinding(Key key, KeyModifiers modifiers, Action handler, Log log, Action<KeyBinding> disposed) : IDisposable
{
    private Action? _handler = handler;

    public Key Key { get; } = key;

    public KeyModifiers Modifiers { get; } = modifiers;

    public bool WasDown { get; set; } = true;

    public void Invoke()
    {
        try
        {
            _handler?.Invoke();
        }
        catch (Exception exception)
        {
            log.Error($"The key binding {Modifiers} {Key} failed", exception);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _handler, null) is not null)
        {
            KeyboardDispatcher.Remove(this);
            disposed(this);
        }
    }
}
