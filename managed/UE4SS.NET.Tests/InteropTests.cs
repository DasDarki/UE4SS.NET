using System.Runtime.InteropServices;
using UE4SS.Interop;
using Xunit;

namespace UE4SS.Tests;

public sealed unsafe class InteropTests
{
    [Fact]
    public void FindsPatternsWithWildcards()
    {
        byte[] code = [0x90, 0x48, 0x8B, 0x05, 1, 2, 0xC3, 0x48, 0x8B, 0x05, 3, 4, 0xC3, 0x48, 0x8B, 0x05];

        Assert.Equal([1, 7], new SignaturePattern("48 8B 05 ?? ?? C3").FindAll(code));
        Assert.Equal([7], new SignaturePattern("?? 8B 05 03").FindAll(code));
        Assert.Empty(new SignaturePattern("FF").FindAll(code));
        Assert.Throws<ArgumentException>(() => new SignaturePattern("??"));
    }

    [Fact]
    public void CallbacksSurviveBeingMovedAndClonedByNativeCode()
    {
        var arguments = new List<nint>();
        var releases = 0;
        var callback = new NativeCallback(arguments.Add, () => releases++);
        var function = (nint*)callback.Address;
        var moved = (nint*)NativeMemory.AlignedAlloc(48, 16);
        var cloned = (nint*)NativeMemory.AlignedAlloc(48, 16);
        new Span<nint>(function, 6).CopyTo(new Span<nint>(moved, 6));
        function[0] = function[5] = 0;
        callback.Dispose();

        cloned[0] = moved[0];
        ((delegate* unmanaged<nint, nint, nint>)(*(nint**)moved[5])[0])(moved[5], (nint)(cloned + 2));
        Call(moved, 1);
        Destroy(moved);
        Assert.Equal(0, releases);
        Call(cloned, 2);
        Destroy(cloned);

        Assert.Equal([1, 2], arguments);
        Assert.Equal(1, releases);
    }

    [Fact]
    public void ObjectsForwardVirtualCallsUntilDisposed()
    {
        var instance = new NativeObject(32, (_, _) => 0, (address, argument) => address + argument);
        var method = (delegate* unmanaged<nint, nint, nint>)(*(nint**)instance.Address)[1];

        Assert.Equal(instance.Address + 5, method(instance.Address, 5));
        instance.Dispose();
        Assert.Equal(0, method(instance.Address, 5));
    }

    [Fact]
    public void ResolvesCallTargets()
    {
        byte[] code = [0xE8, 3, 0, 0, 0, 0x90];
        fixed (byte* start = code)
        {
            Assert.Equal((nint)start + 8, NativeCode.GetCallTarget((nint)start));
            var address = (nint)start + 5;
            Assert.Throws<ArgumentException>(() => NativeCode.GetCallTarget(address));
        }
    }

    [Fact]
    public void MethodTablesReplaceMethodsOfOneObjectUntilDisposed()
    {
        var first = new NativeObject(16, (_, argument) => argument + 1, (_, argument) => argument + 2);
        var second = new NativeObject(16, (_, argument) => argument + 1);
        var originalTable = *(nint*)first.Address;
        var table = new NativeMethodTable(first.Address, 2);
        var original = (delegate* unmanaged<nint, nint, nint>)table[0];
        table.Replace(0, new NativeMethod((instance, argument) => original(instance, argument) * 10));

        Assert.Equal(30, CallMethod(first, 0, 2));
        Assert.Equal(4, CallMethod(first, 1, 2));
        Assert.Equal(3, CallMethod(second, 0, 2));

        table.Dispose();
        Assert.Equal(originalTable, *(nint*)first.Address);
        Assert.Equal(3, CallMethod(first, 0, 2));
    }

    [Fact]
    public void ArraysGrowAndKeepTheirElements()
    {
        FakeEngine.Reset();
        nint* array = stackalloc nint[2];
        array[0] = array[1] = 0;

        for (var coins = 1; coins <= 3; coins++)
        {
            NativeArray.Append((nint)array, "/Script/Game.Inventory").Set("Coins", coins);
        }

        Assert.Equal(3, (int)array[1]);
        Assert.Equal([1, 2, 3], Enumerable.Range(0, 3).Select(index => ((int*)array[0])[index * 2 + 1]));
        NativeMemory.Free((void*)array[0]);
    }

    private static nint CallMethod(NativeObject instance, int index, nint argument) =>
        ((delegate* unmanaged<nint, nint, nint>)(*(nint**)instance.Address)[index])(instance.Address, argument);

    private static void Call(nint* function, nint argument)
    {
        var target = ((delegate* unmanaged<nint, nint>)(*(nint**)function[5])[1])(function[5]);
        ((delegate* unmanaged<nint, nint, void>)function[0])(target, argument);
    }

    private static void Destroy(nint* function)
    {
        ((delegate* unmanaged<nint, void>)(*(nint**)function[5])[2])(function[5]);
        NativeMemory.AlignedFree(function);
    }
}
