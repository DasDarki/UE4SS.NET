using UE4SS.Objects;

namespace UE4SS.Delegates;

public delegate void DelegateCallback(DelegateContext context);

public interface IDelegateRegistry
{
    IDisposable Bind(UObject owner, string propertyName, DelegateCallback callback);
}
