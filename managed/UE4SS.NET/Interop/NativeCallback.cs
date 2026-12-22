using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace UE4SS.Interop;

public sealed unsafe class NativeCallback : IDisposable
{
    private const int Alignment = 16;

    private static readonly ConcurrentDictionary<long, Registration> Registrations = new();
    private static readonly nint* MethodTable = CreateMethodTable();
    private static long _lastId;

    private Function* _function;

    public NativeCallback(Action<nint> invoke, Action? released = null)
    {
        ArgumentNullException.ThrowIfNull(invoke);
        var id = Interlocked.Increment(ref _lastId);
        Registrations[id] = new Registration(invoke, released);
        _function = (Function*)NativeMemory.AlignedAlloc((nuint)sizeof(Function), Alignment);
        *_function = new Function { Invoke = &Invoke, Target = CreateTarget(id) };
    }

    public nint Address => (nint)_function;

    public void Dispose()
    {
        if (_function is null)
        {
            return;
        }

        if (_function->Target is not null)
        {
            Release(_function->Target);
        }

        NativeMemory.AlignedFree(_function);
        _function = null;
    }

    private static Target* CreateTarget(long id)
    {
        var target = (Target*)NativeMemory.Alloc((nuint)sizeof(Target));
        *target = new Target { MethodTable = MethodTable, Id = id };
        return target;
    }

    private static nint* CreateMethodTable()
    {
        var table = (nint*)NativeMemory.Alloc(4, (nuint)sizeof(nint));
        table[0] = (nint)(delegate* unmanaged<Target*, TargetStorage*, Target*>)&Clone;
        table[1] = (nint)(delegate* unmanaged<Target*, Target*>)&GetAddress;
        table[2] = (nint)(delegate* unmanaged<Target*, void>)&Destroy;
        table[3] = (nint)(delegate* unmanaged<Target*, int, Target*>)&Destruct;
        return table;
    }

    [UnmanagedCallersOnly]
    private static void Invoke(Target* target, nint argument)
    {
        if (!Registrations.TryGetValue(target->Id, out var registration))
        {
            return;
        }

        try
        {
            registration.Invoke(argument);
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("A native callback failed", exception);
        }
    }

    [UnmanagedCallersOnly]
    private static Target* Clone(Target* target, TargetStorage* storage)
    {
        if (Registrations.TryGetValue(target->Id, out var registration))
        {
            registration.AddReference();
        }

        return storage->Target = CreateTarget(target->Id);
    }

    [UnmanagedCallersOnly]
    private static Target* GetAddress(Target* target) => target;

    [UnmanagedCallersOnly]
    private static void Destroy(Target* target) => Release(target);

    [UnmanagedCallersOnly]
    private static Target* Destruct(Target* target, int flags) => target;

    private static void Release(Target* target)
    {
        var id = target->Id;
        NativeMemory.Free(target);
        if (!Registrations.TryGetValue(id, out var registration) || !registration.RemoveReference())
        {
            return;
        }

        Registrations.TryRemove(id, out _);
        try
        {
            registration.Released?.Invoke();
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("Releasing a native callback failed", exception);
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 48)]
    private struct Function
    {
        [FieldOffset(0)]
        public delegate* unmanaged<Target*, nint, void> Invoke;

        [FieldOffset(40)]
        public Target* Target;
    }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct TargetStorage
    {
        [FieldOffset(24)]
        public Target* Target;
    }

    private struct Target
    {
        public nint* MethodTable;
        public long Id;
    }

    private sealed class Registration(Action<nint> invoke, Action? released)
    {
        private int _references = 1;

        public Action<nint> Invoke { get; } = invoke;

        public Action? Released { get; } = released;

        public void AddReference() => Interlocked.Increment(ref _references);

        public bool RemoveReference() => Interlocked.Decrement(ref _references) == 0;
    }
}
