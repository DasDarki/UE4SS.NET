namespace UE4SS.Objects;

internal sealed class CallbackScope : IMemoryOwner, IDisposable
{
    private bool _ended;

    public nint Address => !_ended ? 0 : throw new InvalidOperationException("Arguments are only valid during the callback. Use Copy to keep a struct.");

    public void Dispose() => _ended = true;
}
