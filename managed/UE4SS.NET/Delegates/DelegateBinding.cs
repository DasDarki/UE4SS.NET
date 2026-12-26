using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Delegates;

internal sealed unsafe class DelegateBinding(
    UObject owner,
    PropertyLayout property,
    ObjectHandle signature,
    DelegateCallback callback,
    Log log,
    Action<DelegateBinding> disposed) : IDisposable
{
    private DelegateCallback? _callback = callback;
    private ObjectHandle _receiver;

    public bool IsStale => !owner.IsValid;

    public void Attach(long token)
    {
        var receiver = Native.Api.CreateReceiver(token);
        Native.Require(receiver != 0 ? 1 : 0, "Creating a delegate receiver");
        _receiver = Native.Api.GetHandle(receiver);
        var instance = owner.Address;
        if (Native.Api.BindDelegate(property.Address, instance, instance + property.Offset, receiver) == 0)
        {
            Native.Api.ReleaseReceiver(receiver);
            throw new InvalidOperationException($"Binding {property.Name} failed. The UE4SS log contains the reason.");
        }
    }

    public void Detach()
    {
        var receiver = Native.Api.ResolveHandle(_receiver);
        if (receiver == 0)
        {
            return;
        }

        var instance = Native.Api.ResolveHandle(owner.Handle);
        if (instance != 0)
        {
            Native.Api.UnbindDelegate(property.Address, instance, instance + property.Offset, receiver);
        }

        Native.Api.ReleaseReceiver(receiver);
    }

    public void Invoke(nint parameters)
    {
        if (_callback is not { } callback)
        {
            return;
        }

        try
        {
            using var scope = new CallbackScope();
            callback(new DelegateContext(owner, signature.Resolve(), parameters, scope));
        }
        catch (Exception exception)
        {
            log.Error($"Delegate {property.Name} failed", exception);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _callback, null) is null)
        {
            return;
        }

        DelegateDispatcher.Remove(this);
        disposed(this);
    }
}
