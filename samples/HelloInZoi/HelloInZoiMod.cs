using InZoi.Api;
using UE4SS;
using UE4SS.Hooks;
using UE4SS.Input;

namespace HelloInZoi;

public sealed class HelloInZoiMod : Mod
{
    protected override void OnLoad()
    {
        var game = InZoiGame.For(this);
        game.OnPlayerRestarted(player => Log.Info($"Player restarted: {player.Name}"));
        Keyboard.Bind(Key.F8, KeyModifiers.Control, () => ListCharacters(game));
        Hooks.Before("/Script/Engine.PlayerController:SetViewTargetWithBlend", OnViewTargetChanging);
        Log.Info("Hello from C#");
    }

    protected override void OnUnload() => Log.Info("Goodbye from C#");

    private void ListCharacters(InZoiGame game)
    {
        var characters = game.Characters;
        Log.Info($"{characters.Count} characters are loaded");
        foreach (var character in characters.Take(10))
        {
            Log.Info($"{character.Name}, indoors: {character.IsIndoors}");
        }
    }

    [Hook("/Script/Engine.PlayerController:ClientSetHUD", HookPhase.After)]
    private void OnHudChanged(HookContext context) => Log.Info($"HUD changed by {context.Object.Name}");

    private void OnViewTargetChanging(HookContext context) =>
        Log.Info($"View target changes over {context.GetArgument<float>("BlendTime")} seconds");
}
