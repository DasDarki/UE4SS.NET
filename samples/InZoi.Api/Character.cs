using UE4SS.Objects;

namespace InZoi.Api;

public sealed class Character(ObjectHandle handle) : UObject(handle), IUnrealObject<Character>
{
    static string IUnrealObject<Character>.ClassPath => "/Script/BlueClient.B1Character";

    static Character IUnrealObject<Character>.Create(ObjectHandle handle) => new(handle);

    public bool IsIndoors => Call<bool>("IsInClosedSpaceAnyway");

    public UObject? Vehicle => Call<UObject?>("GetCurrentRidingVehicle");
}
