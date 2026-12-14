using System.Collections.Concurrent;

namespace UE4SS;

public static class GameThread
{
    private static readonly ConcurrentQueue<Action> Pending = new();
    private static readonly GameThreadSynchronizationContext Context = new();
    private static int _threadId;

    public static bool IsCurrent => Environment.CurrentManagedThreadId == Volatile.Read(ref _threadId);

    public static void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Pending.Enqueue(action);
    }

    public static Task InvokeAsync(Action action) => InvokeAsync(() =>
    {
        action();
        return true;
    });

    public static Task<T> InvokeAsync<T>(Func<T> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                completion.SetResult(function());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        return completion.Task;
    }

    public static void VerifyAccess()
    {
        if (!IsCurrent)
        {
            throw new InvalidOperationException("This operation is only allowed on the game thread. Use GameThread.Post or GameThread.InvokeAsync.");
        }
    }

    internal static void Enter()
    {
        Volatile.Write(ref _threadId, Environment.CurrentManagedThreadId);
        SynchronizationContext.SetSynchronizationContext(Context);
    }

    internal static void RunPending()
    {
        for (var remaining = Pending.Count; remaining > 0 && Pending.TryDequeue(out var action); remaining--)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                Log.Runtime.Error("A game thread action failed", exception);
            }
        }
    }

    private sealed class GameThreadSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state) => GameThread.Post(() => callback(state));

        public override void Send(SendOrPostCallback callback, object? state)
        {
            if (IsCurrent)
            {
                callback(state);
                return;
            }

            InvokeAsync(() => callback(state)).GetAwaiter().GetResult();
        }

        public override SynchronizationContext CreateCopy() => this;
    }
}
