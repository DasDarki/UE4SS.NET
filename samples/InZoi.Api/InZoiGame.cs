using UE4SS;
using UE4SS.Hooks;
using UE4SS.Objects;

namespace InZoi.Api;

public sealed class InZoiGame(IHookRegistry hooks, IObjectWatcher objects) : IDisposable
{
    private readonly List<IDisposable> _subscriptions = [];

    public static InZoiGame For(Mod mod) => mod.Own(new InZoiGame(mod.Hooks, mod.Objects));

    public IReadOnlyList<Character> Characters => UObject.FindAll<Character>();

    public IDisposable OnPlayerRestarted(Action<PlayerController> handler) =>
        Track(hooks.After("/Script/Engine.PlayerController:ClientRestart", context => handler(context.GetObject<PlayerController>())));

    public IDisposable OnCharacterCreated(Action<Character> handler) => Track(objects.OnCreated(handler));

    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
    }

    private IDisposable Track(IDisposable subscription)
    {
        _subscriptions.Add(subscription);
        return subscription;
    }
}
