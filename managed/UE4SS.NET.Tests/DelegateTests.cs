using UE4SS.Delegates;
using UE4SS.Objects;
using Xunit;

namespace UE4SS.Tests;

public sealed unsafe class DelegateTests : IDisposable
{
    private readonly DelegateRegistry _delegates = new(new Log("Test"));

    public DelegateTests() => FakeEngine.Reset();

    private static UObject Player => UObject.FromAddress(FakeEngine.Player)!;

    public void Dispose()
    {
        _delegates.Dispose();
        FakeEngine.BoundDelegates.Clear();
    }

    [Fact]
    public void ReadsAndChangesArgumentsUntilDisposed()
    {
        var damages = new List<float>();
        var binding = _delegates.Bind(Player, "OnDamaged", context =>
        {
            damages.Add(context.GetArgument<float>("Damage"));
            context.SetArgument("Damage", 1F);
            context.SetReturnValue(5);
        });
        var parameters = stackalloc byte[16];
        *(float*)parameters = 25F;
        var token = FakeEngine.Receivers[FakeEngine.Receiver];

        DelegateDispatcher.Dispatch(token, (nint)parameters);
        binding.Dispose();
        DelegateDispatcher.Dispatch(token, (nint)parameters);

        Assert.Equal([25F], damages);
        Assert.Equal(1F, *(float*)parameters);
        Assert.Equal(5, *(int*)(parameters + 8));
        Assert.Empty(FakeEngine.BoundDelegates);
        Assert.Empty(FakeEngine.Receivers);
    }

    [Fact]
    public void ReleasesTheReceiverWhenTheOwnerIsGone()
    {
        _delegates.Bind(Player, "OnDamaged", _ => { });
        FakeEngine.DestroyPlayer();
        Thread.Sleep(1100);

        DelegateDispatcher.ReleaseStale();

        Assert.Empty(FakeEngine.Receivers);
        Assert.Single(FakeEngine.BoundDelegates);
    }

    [Fact]
    public void RejectsOtherProperties() =>
        Assert.Throws<InvalidCastException>(() => _delegates.Bind(Player, "Scores", _ => { }));
}
