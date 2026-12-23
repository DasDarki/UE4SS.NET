namespace UE4SS.Hooks;

internal sealed class Hook(string functionPath, HookCallback? before, HookCallback? after, Log log, Action<Hook> disposed) : IHook
{
    private HookCallback? _before = before;
    private HookCallback? _after = after;
    private int _threadWarnings;

    public string FunctionPath { get; } = functionPath;

    public HookState State { get; set; } = HookState.Pending;

    public long Token { get; set; }

    public bool Handles(HookPhase phase) => (phase == HookPhase.Before ? _before : _after) is not null;

    public void Invoke(HookPhase phase, HookContext context)
    {
        var callback = phase == HookPhase.Before ? _before : _after;
        if (callback is null || State == HookState.Disposed)
        {
            return;
        }

        if (!GameThread.IsCurrent && Interlocked.Exchange(ref _threadWarnings, 1) == 0)
        {
            log.Warning($"{FunctionPath} is also called outside the game thread. Use GameThread.Post for everything that needs it.");
        }

        try
        {
            callback(context);
        }
        catch (Exception exception)
        {
            log.Error($"Hook {phase} {FunctionPath} failed", exception);
        }
    }

    public void Dispose()
    {
        if (State == HookState.Disposed)
        {
            return;
        }

        HookDispatcher.Remove(this);
        _before = null;
        _after = null;
        disposed(this);
    }
}
