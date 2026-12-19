using UE4SS.Objects;

namespace UE4SS.Hooks;

internal sealed class HookScope : IMemoryOwner, IDisposable
{
    private bool _ended;

    public nint Address => !_ended ? 0 : throw new InvalidOperationException("Hook arguments are only valid during the callback. Use Copy to keep a struct.");

    public void Dispose() => _ended = true;
}
