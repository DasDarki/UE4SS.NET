using GameApi;
using UE4SS;
using UE4SS.Hooks;

namespace HelloWorld;

public sealed class HelloWorldMod : Mod
{
    protected override void OnLoad()
    {
        Game.For(this).OnPlayerRestarted(player => Log.Info($"Player restarted: {player.Name}"));
        Log.Info("Hello from C#");
    }

    protected override void OnUnload() => Log.Info("Goodbye from C#");

    [Hook("/Script/Engine.PlayerController:ClientSetHUD", HookPhase.After)]
    private void OnHudChanged(HookContext context) => Log.Info($"HUD changed by {context.Object.Name}");
}
