using System.Reflection;

namespace UE4SS.Hooks;

internal sealed class HookRegistry(Log log) : IHookRegistry, IDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<Hook> _hooks = [];
    private bool _disposed;

    public IHook Register(string functionPath, HookCallback? before = null, HookCallback? after = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionPath);
        if (before is null && after is null)
        {
            throw new ArgumentException("A hook needs at least one callback.");
        }

        var hook = new Hook(NormalizePath(functionPath), before, after, log, Forget);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _hooks.Add(hook);
        }

        HookDispatcher.Add(hook);
        return hook;
    }

    public IReadOnlyList<IHook> RegisterAttributed(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var registrations = target.GetType()
            .GetMethods(flags)
            .SelectMany(method => method.GetCustomAttributes<HookAttribute>().Select(attribute => (Attribute: attribute, Callback: CreateCallback(method, target))))
            .ToArray();
        return registrations
            .Select(registration => registration.Attribute.Phase == HookPhase.Before
                ? Register(registration.Attribute.FunctionPath, before: registration.Callback)
                : Register(registration.Attribute.FunctionPath, after: registration.Callback))
            .ToArray();
    }

    public void Dispose()
    {
        Hook[] hooks;
        lock (_gate)
        {
            _disposed = true;
            hooks = [.. _hooks];
        }

        foreach (var hook in hooks)
        {
            hook.Dispose();
        }
    }

    private void Forget(Hook hook)
    {
        lock (_gate)
        {
            _hooks.Remove(hook);
        }
    }

    private static HookCallback CreateCallback(MethodInfo method, object target)
    {
        var callback = (HookCallback?)Delegate.CreateDelegate(typeof(HookCallback), method.IsStatic ? null : target, method, false);
        return callback ?? throw new InvalidOperationException($"{method.DeclaringType}.{method.Name} must have the signature void({nameof(HookContext)}).");
    }

    private static string NormalizePath(string path)
    {
        var trimmed = path.Trim();
        return trimmed.StartsWith("Function ", StringComparison.Ordinal) ? trimmed["Function ".Length..] : trimmed;
    }
}
