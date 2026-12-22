using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace UE4SS.Interop;

public sealed unsafe class NativeObject : IDisposable
{
    private const int MaximumMethods = 4;

    private static readonly ConcurrentDictionary<nint, NativeMethod[]> Methods = new();
    private static readonly nint* MethodTable = CreateMethodTable();

    public NativeObject(int size, params NativeMethod[] methods)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, sizeof(nint));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(methods.Length, MaximumMethods);
        Address = (nint)NativeMemory.AllocZeroed((nuint)size);
        *(nint**)Address = MethodTable;
        Methods[Address] = methods;
    }

    public nint Address { get; }

    public void Dispose() => Methods.TryRemove(Address, out _);

    private static nint* CreateMethodTable()
    {
        var table = (nint*)NativeMemory.Alloc(MaximumMethods, (nuint)sizeof(nint));
        table[0] = (nint)(delegate* unmanaged<nint, nint, nint>)&CallFirst;
        table[1] = (nint)(delegate* unmanaged<nint, nint, nint>)&CallSecond;
        table[2] = (nint)(delegate* unmanaged<nint, nint, nint>)&CallThird;
        table[3] = (nint)(delegate* unmanaged<nint, nint, nint>)&CallFourth;
        return table;
    }

    [UnmanagedCallersOnly]
    private static nint CallFirst(nint instance, nint argument) => Call(0, instance, argument);

    [UnmanagedCallersOnly]
    private static nint CallSecond(nint instance, nint argument) => Call(1, instance, argument);

    [UnmanagedCallersOnly]
    private static nint CallThird(nint instance, nint argument) => Call(2, instance, argument);

    [UnmanagedCallersOnly]
    private static nint CallFourth(nint instance, nint argument) => Call(3, instance, argument);

    private static nint Call(int index, nint instance, nint argument)
    {
        try
        {
            return Methods.TryGetValue(instance, out var methods) && index < methods.Length ? methods[index](instance, argument) : 0;
        }
        catch (Exception exception)
        {
            Log.Runtime.Error("A native method failed", exception);
            return 0;
        }
    }
}
