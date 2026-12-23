using UE4SS.Hooks;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace UE4SS.Tests;

public sealed unsafe class HookTests : IDisposable
{
    private readonly IHookRegistry _hooks = new HookRegistry(new Log("Test"));

    public HookTests() => FakeEngine.Reset();

    public void Dispose()
    {
        ((IDisposable)_hooks).Dispose();
        HookDispatcher.ApplyPendingChanges();
    }

    [Fact]
    public void ManualHookReadsAndChangesArgumentsAndReturnValue()
    {
        var damage = 0F;
        _hooks.Register(
            FakeEngine.FunctionPath,
            context =>
            {
                damage = context.GetArgument<float>("Damage");
                context.SetArgument("Damage", 0F);
                context.SetArgument("bInvincible", true);
            },
            context => context.SetReturnValue(context.GetReturnValue<int>() + 1));
        HookDispatcher.ApplyPendingChanges();

        var arguments = stackalloc byte[16];
        *(float*)arguments = 25F;
        arguments[4] = 1;
        var result = 41;
        FakeEngine.Fire(HookPhase.Before, arguments, &result);
        FakeEngine.Fire(HookPhase.After, arguments, &result);

        Assert.Equal(25F, damage);
        Assert.Equal(0F, *(float*)arguments);
        Assert.Equal(3, arguments[4]);
        Assert.Equal(42, result);
    }

    [Fact]
    public void AttributedHooksUseTheSameRegistry()
    {
        var target = new AttributedTarget();
        var hook = Assert.Single(_hooks.RegisterAttributed(target));
        HookDispatcher.ApplyPendingChanges();

        FakeEngine.Fire(HookPhase.After, null);

        Assert.Equal(HookState.Active, hook.State);
        Assert.Equal(1, target.Calls);
    }

    [Fact]
    public void DisposedHookStopsImmediatelyAndIsRemovedOnTheNextTick()
    {
        var calls = 0;
        var hook = _hooks.Before(FakeEngine.FunctionPath, _ => calls++);
        HookDispatcher.ApplyPendingChanges();

        hook.Dispose();
        FakeEngine.Fire(HookPhase.Before, null);

        Assert.Equal(0, calls);
        Assert.Equal(HookState.Disposed, hook.State);
        Assert.Single(FakeEngine.RegisteredHooks);
        HookDispatcher.ApplyPendingChanges();
        Assert.Empty(FakeEngine.RegisteredHooks);
    }

    [Fact]
    public void HookCanDisposeItself()
    {
        var calls = 0;
        IHook? hook = null;
        hook = _hooks.Before(FakeEngine.FunctionPath, _ =>
        {
            calls++;
            hook!.Dispose();
        });
        HookDispatcher.ApplyPendingChanges();

        FakeEngine.Fire(HookPhase.Before, null);
        FakeEngine.Fire(HookPhase.Before, null);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void HookWaitsForFunctionsThatAreLoadedLater()
    {
        FakeEngine.FunctionLoaded = false;
        var hook = _hooks.Before(FakeEngine.FunctionPath, _ => { });
        HookDispatcher.ApplyPendingChanges();
        Assert.Equal(HookState.Pending, hook.State);

        FakeEngine.FunctionLoaded = true;
        Thread.Sleep(1100);
        HookDispatcher.ApplyPendingChanges();

        Assert.Equal(HookState.Active, hook.State);
    }

    [Fact]
    public void ExceptionsStayInsideTheHook()
    {
        _hooks.Before(FakeEngine.FunctionPath, _ => throw new InvalidOperationException("broken"));
        HookDispatcher.ApplyPendingChanges();

        FakeEngine.Fire(HookPhase.Before, null);

        Assert.Contains(FakeEngine.Messages, message => message.StartsWith("3:[Test]") && message.Contains("broken"));
    }

    [Fact]
    public void WrongArgumentTypeIsRejected()
    {
        _hooks.Before(FakeEngine.FunctionPath, context => context.GetArgument<int>("Damage"));
        HookDispatcher.ApplyPendingChanges();
        var arguments = stackalloc byte[16];

        FakeEngine.Fire(HookPhase.Before, arguments);

        Assert.Contains(FakeEngine.Messages, message => message.Contains(nameof(InvalidCastException)));
    }

    [Fact]
    public void BeforeHookCanSkipTheOriginalAndProvideAResult()
    {
        _hooks.Before(FakeEngine.FunctionPath, context =>
        {
            context.SkipOriginal();
            context.SetReturnValue(7);
        });
        HookDispatcher.ApplyPendingChanges();
        var arguments = stackalloc byte[16];
        var result = 0;

        FakeEngine.Fire(HookPhase.Before, arguments, &result);

        Assert.Equal((nint)arguments, FakeEngine.SkippedStack);
        Assert.Equal(7, result);
    }

    [Fact]
    public void AfterHookCannotSkipTheOriginal()
    {
        _hooks.After(FakeEngine.FunctionPath, context => context.SkipOriginal());
        HookDispatcher.ApplyPendingChanges();

        FakeEngine.Fire(HookPhase.After, null);

        Assert.Contains(FakeEngine.Messages, message => message.Contains("Only a before hook"));
    }

    [Fact]
    public void WarnsOnceAboutCallsOutsideTheGameThread()
    {
        var calls = 0;
        _hooks.Before(FakeEngine.FunctionPath, _ => calls++);
        HookDispatcher.ApplyPendingChanges();
        FakeEngine.Fire(HookPhase.Before, null);
        Assert.DoesNotContain(FakeEngine.Messages, message => message.Contains("outside the game thread"));

        var thread = new Thread(() =>
        {
            FakeEngine.Fire(HookPhase.Before, null);
            FakeEngine.Fire(HookPhase.Before, null);
        });
        thread.Start();
        thread.Join();

        Assert.Equal(3, calls);
        Assert.Single(FakeEngine.Messages, message => message.StartsWith("2:[Test]") && message.Contains("outside the game thread"));
    }

    private sealed class AttributedTarget
    {
        public int Calls { get; private set; }

        [Hook(FakeEngine.FunctionPath, HookPhase.After)]
        private void OnTakeDamage(HookContext context) => Calls++;
    }
}
