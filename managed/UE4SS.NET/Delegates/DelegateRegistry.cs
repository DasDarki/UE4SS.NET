using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Delegates;

internal sealed unsafe class DelegateRegistry(Log log) : IDelegateRegistry, IDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<DelegateBinding> _bindings = [];
    private bool _disposed;

    public IDisposable Bind(UObject owner, string propertyName, DelegateCallback callback)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(callback);
        GameThread.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        var property = PropertyCache.Get(Native.Api.GetClass(owner.Address), propertyName);
        if (!property.TypeName.EndsWith("DelegateProperty", StringComparison.Ordinal))
        {
            throw new InvalidCastException($"{property.Name} is a {property.TypeName} and not a delegate.");
        }

        var signature = Native.Api.GetHandle(property.GetLink(PropertyLink.Signature));
        var binding = new DelegateBinding(owner, property, signature, callback, log, Forget);
        DelegateDispatcher.Add(binding);
        lock (_gate)
        {
            _bindings.Add(binding);
        }

        return binding;
    }

    public void Dispose()
    {
        DelegateBinding[] bindings;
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

    private void Forget(DelegateBinding binding)
    {
        lock (_gate)
        {
            _bindings.Remove(binding);
        }
    }
}
