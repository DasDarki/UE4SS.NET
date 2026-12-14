namespace UE4SS.Hooks;

public delegate void HookCallback(HookContext context);

public interface IHookRegistry
{
    IHook Register(string functionPath, HookCallback? before = null, HookCallback? after = null);

    IHook Before(string functionPath, HookCallback callback) => Register(functionPath, before: callback);

    IHook After(string functionPath, HookCallback callback) => Register(functionPath, after: callback);

    IReadOnlyList<IHook> RegisterAttributed(object target);
}

public interface IHook : IDisposable
{
    string FunctionPath { get; }

    HookState State { get; }
}
