using System.Runtime.InteropServices;
using UE4SS.Delegates;
using UE4SS.Hooks;
using UE4SS.Input;
using UE4SS.Objects;

namespace UE4SS.Runtime;

internal static unsafe class Bootstrap
{
    private static readonly Lock Gate = new();
    private static ModManager? _modManager;
    private static bool _modsLoaded;

    [UnmanagedCallersOnly]
    public static int Initialize(NativeApi* nativeApi, int managedApiSize, ManagedApi* managedApi, char* modsDirectory)
    {
        if (nativeApi->AbiVersion != NativeApi.ExpectedAbiVersion
            || nativeApi->Size != sizeof(NativeApi)
            || managedApiSize != sizeof(ManagedApi))
        {
            return 0;
        }

        try
        {
            Native.Bind(nativeApi);
            managedApi->Tick = &OnTick;
            managedApi->Hook = &OnHook;
            managedApi->Shutdown = &OnShutdown;
            managedApi->ObjectCreated = &OnObjectCreated;
            managedApi->DelegateInvoked = &OnDelegateInvoked;
            lock (Gate)
            {
                _modManager = new ModManager(new string(modsDirectory));
                _modsLoaded = false;
            }

            Log.Runtime.Info($"Running on {RuntimeInformation.FrameworkDescription}");
            return 1;
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Initialization failed", exception);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnTick(float deltaSeconds)
    {
        try
        {
            lock (Gate)
            {
                if (_modManager is null)
                {
                    return;
                }

                GameThread.Enter();
                if (!_modsLoaded)
                {
                    _modsLoaded = true;
                    _modManager.LoadAll();
                }

                HookDispatcher.ApplyPendingChanges();
                ObjectWatchDispatcher.ApplyPendingChanges();
                DelegateDispatcher.ReleaseStale();
                OwnedMemory.ReleasePending();
                GameThread.RunPending();
                KeyboardDispatcher.Poll();
                _modManager.Tick(deltaSeconds);
            }
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Tick failed", exception);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnHook(long token, int phase, HookFrame* frame) =>
        HookDispatcher.Dispatch(token, (HookPhase)phase, frame);

    [UnmanagedCallersOnly]
    private static void OnObjectCreated(long token, nint address)
    {
        GameThread.Enter();
        ObjectWatchDispatcher.Dispatch(token, address);
    }

    [UnmanagedCallersOnly]
    private static void OnDelegateInvoked(long token, nint parameters) => DelegateDispatcher.Dispatch(token, parameters);

    [UnmanagedCallersOnly]
    private static void OnShutdown()
    {
        try
        {
            lock (Gate)
            {
                _modManager?.UnloadAll();
                _modManager = null;
            }
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Shutdown failed", exception);
        }
    }
}
