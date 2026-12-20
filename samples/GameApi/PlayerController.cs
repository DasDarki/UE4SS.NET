using UE4SS.Objects;

namespace GameApi;

public sealed class PlayerController(ObjectHandle handle) : UObject(handle), IUnrealObject<PlayerController>
{
    static string IUnrealObject<PlayerController>.ClassPath => "/Script/Engine.PlayerController";

    static PlayerController IUnrealObject<PlayerController>.Create(ObjectHandle handle) => new(handle);

    public bool ShowMouseCursor
    {
        get => Get<bool>("bShowMouseCursor");
        set => Set("bShowMouseCursor", value);
    }
}
