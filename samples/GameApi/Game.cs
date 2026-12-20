using UE4SS;
using UE4SS.Hooks;
using UE4SS.Objects;

namespace GameApi;

public sealed class Game(IHookRegistry hooks)
{
    public static Game For(Mod mod) => new(mod.Hooks);

    public IHook OnPlayerRestarted(Action<PlayerController> handler) =>
        hooks.After("/Script/Engine.PlayerController:ClientRestart", context => handler(context.GetObject<PlayerController>()));
}
