using InZoi.Api;
using UE4SS;
using UE4SS.Hooks;

namespace HelloInZoi;

public sealed class HelloInZoiMod : Mod
{
    protected override void OnLoad()
    {
        InZoiGame.For(this).OnPlayerRestarted(player => Log.Info($"Player restarted: {player.Name}"));
        Hooks.Before("/Script/Engine.PlayerController:SetViewTargetWithBlend", OnViewTargetChanging);
        Log.Info("Hello from C#");
    }

    protected override void OnUnload() => Log.Info("Goodbye from C#");

    [Hook("/Script/Engine.PlayerController:ClientSetHUD", HookPhase.After)]
    private void OnHudChanged(HookContext context) => Log.Info($"HUD changed by {context.Object.Name}");

    private void OnViewTargetChanging(HookContext context) =>
        Log.Info($"View target changes over {context.GetArgument<float>("BlendTime")} seconds");
}
