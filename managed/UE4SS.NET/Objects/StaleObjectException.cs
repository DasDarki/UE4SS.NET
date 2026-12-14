namespace UE4SS.Objects;

public sealed class StaleObjectException() : InvalidOperationException("The Unreal object no longer exists.");
