using System.Collections.Concurrent;
using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Hooks;

internal static class HookDispatcher
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);
    private static readonly ConcurrentDictionary<long, Hook> Active = new();
    private static readonly ConcurrentQueue<Hook> Added = new();
    private static readonly ConcurrentQueue<long> Removed = new();
    private static readonly List<Hook> Unresolved = [];
    private static readonly Lock Gate = new();
    private static long _lastToken;
    private static long _lastRetry;

    public static void Add(Hook hook) => Added.Enqueue(hook);

    public static void Remove(Hook hook)
    {
        lock (Gate)
        {
            hook.State = HookState.Disposed;
            if (hook.Token != 0 && Active.TryRemove(hook.Token, out _))
            {
                Removed.Enqueue(hook.Token);
            }
        }
    }

    public static unsafe void ApplyPendingChanges()
    {
        while (Removed.TryDequeue(out var token))
        {
            Native.Api.UnregisterHook(token);
        }

        if (Unresolved.Count > 0 && TimeProvider.System.GetElapsedTime(_lastRetry) >= RetryInterval)
        {
            _lastRetry = TimeProvider.System.GetTimestamp();
            Unresolved.RemoveAll(hook => hook.State != HookState.Pending || TryActivate(hook));
        }

        while (Added.TryDequeue(out var hook))
        {
            if (hook.State == HookState.Pending && !TryActivate(hook))
            {
                Unresolved.Add(hook);
            }
        }
    }

    public static unsafe void Dispatch(long token, HookPhase phase, HookFrame* frame)
    {
        try
        {
            if (Active.TryGetValue(token, out var hook) && hook.Handles(phase))
            {
                using var scope = new CallbackScope();
                hook.Invoke(phase, new HookContext(frame, phase, scope));
            }
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Hook dispatch failed", exception);
        }
    }

    private static unsafe bool TryActivate(Hook hook)
    {
        var function = Native.FindObject(hook.FunctionPath);
        if (function == 0)
        {
            return false;
        }

        lock (Gate)
        {
            if (hook.State != HookState.Pending)
            {
                return true;
            }

            var token = ++_lastToken;
            if (Native.Api.RegisterHook(function, token) == 0)
            {
                hook.State = HookState.Failed;
                Log.Runtime.Error($"{hook.FunctionPath} could not be hooked");
                return true;
            }

            hook.Token = token;
            hook.State = HookState.Active;
            Active[token] = hook;
        }

        Log.Runtime.Verbose($"Hooked {hook.FunctionPath}");
        return true;
    }
}
