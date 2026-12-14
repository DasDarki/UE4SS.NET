using UE4SS;
using UE4SS.Hooks;

namespace InZoi.Api;

public sealed class InZoiGame(IHookRegistry hooks) : IDisposable
{
    private readonly List<IHook> _hooks = [];

    public static InZoiGame For(Mod mod) => mod.Own(new InZoiGame(mod.Hooks));

    public IDisposable OnPlayerRestarted(Action<PlayerController> handler)
    {
        var hook = hooks.After("/Script/Engine.PlayerController:ClientRestart", context => handler(context.GetObject<PlayerController>()));
        _hooks.Add(hook);
        return hook;
    }

    public void Dispose()
    {
        foreach (var hook in _hooks)
        {
            hook.Dispose();
        }

        _hooks.Clear();
    }
}
