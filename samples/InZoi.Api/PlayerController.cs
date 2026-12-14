using UE4SS.Objects;

namespace InZoi.Api;

public sealed class PlayerController(ObjectHandle handle) : UObject(handle), IUnrealObject<PlayerController>
{
    public static string ClassPath => "/Script/Engine.PlayerController";

    public static PlayerController Create(ObjectHandle handle) => new(handle);

    public bool ShowMouseCursor
    {
        get => Get<bool>("bShowMouseCursor");
        set => Set("bShowMouseCursor", value);
    }
}
