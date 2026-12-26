using System.Collections.Concurrent;

namespace UE4SS.Delegates;

internal static class DelegateDispatcher
{
    private static readonly TimeSpan StaleCheckInterval = TimeSpan.FromSeconds(1);
    private static readonly ConcurrentDictionary<long, DelegateBinding> Active = new();
    private static long _lastToken;
    private static long _lastStaleCheck;

    public static void Add(DelegateBinding binding)
    {
        var token = ++_lastToken;
        binding.Attach(token);
        Active[token] = binding;
    }

    public static void Remove(DelegateBinding binding)
    {
        if (GameThread.IsCurrent)
        {
            Detach(binding);
        }
        else
        {
            GameThread.Post(() => Detach(binding));
        }
    }

    public static void ReleaseStale()
    {
        if (Active.IsEmpty || TimeProvider.System.GetElapsedTime(_lastStaleCheck) < StaleCheckInterval)
        {
            return;
        }

        _lastStaleCheck = TimeProvider.System.GetTimestamp();
        foreach (var binding in Active.Values.Where(binding => binding.IsStale))
        {
            binding.Dispose();
        }
    }

    public static void Dispatch(long token, nint parameters)
    {
        try
        {
            if (Active.TryGetValue(token, out var binding))
            {
                binding.Invoke(parameters);
            }
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Delegate dispatch failed", exception);
        }
    }

    private static void Detach(DelegateBinding binding)
    {
        foreach (var (token, _) in Active.Where(entry => entry.Value == binding))
        {
            Active.TryRemove(token, out _);
        }

        binding.Detach();
    }
}
