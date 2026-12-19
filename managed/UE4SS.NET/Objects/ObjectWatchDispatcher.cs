using System.Collections.Concurrent;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal static unsafe class ObjectWatchDispatcher
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);
    private static readonly ConcurrentDictionary<long, ObjectWatch> Active = new();
    private static readonly ConcurrentQueue<ObjectWatch> Added = new();
    private static readonly ConcurrentQueue<ObjectWatch> Removed = new();
    private static readonly List<ObjectWatch> Unresolved = [];
    private static long _lastToken;
    private static long _lastRetry;

    public static void Add(ObjectWatch watch) => Added.Enqueue(watch);

    public static void Remove(ObjectWatch watch) => Removed.Enqueue(watch);

    public static void ApplyPendingChanges()
    {
        while (Removed.TryDequeue(out var watch))
        {
            Unresolved.Remove(watch);
            if (Active.TryRemove(watch.Token, out _))
            {
                Native.Api.UnwatchClass(watch.Token);
            }
        }

        if (Unresolved.Count > 0 && TimeProvider.System.GetElapsedTime(_lastRetry) >= RetryInterval)
        {
            _lastRetry = TimeProvider.System.GetTimestamp();
            Unresolved.RemoveAll(watch => watch.IsDisposed || TryActivate(watch));
        }

        while (Added.TryDequeue(out var watch))
        {
            if (!watch.IsDisposed && !TryActivate(watch))
            {
                Unresolved.Add(watch);
            }
        }
    }

    public static void Dispatch(long token, nint address)
    {
        try
        {
            if (Active.TryGetValue(token, out var watch))
            {
                watch.Invoke(UObject.FromAddress(address)!);
            }
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Object dispatch failed", exception);
        }
    }

    private static bool TryActivate(ObjectWatch watch)
    {
        var type = Native.FindObject(watch.ClassPath);
        if (type == 0)
        {
            return false;
        }

        watch.Token = ++_lastToken;
        if (Native.Api.WatchClass(type, watch.Token) == 0)
        {
            Log.Runtime.Error($"{watch.ClassPath} could not be watched");
            return true;
        }

        Active[watch.Token] = watch;
        return true;
    }
}
