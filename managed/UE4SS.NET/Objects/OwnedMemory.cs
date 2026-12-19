using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

internal sealed unsafe class OwnedMemory : IMemoryOwner
{
    private static readonly ConcurrentQueue<Allocation> Released = new();
    private readonly Allocation _allocation;

    private OwnedMemory(Allocation allocation) => _allocation = allocation;

    ~OwnedMemory() => Released.Enqueue(_allocation);

    public nint Address => _allocation.Address;

    public static OwnedMemory Create(PropertyLayout property)
    {
        var address = Allocate((long)property.ElementSize * Math.Max(property.ArrayDimension, 1));
        Initialize(address, Native.Api.InitializeValue(property.Address, address));
        return new OwnedMemory(new Allocation(address, property.Address, property.Owner, false));
    }

    public static OwnedMemory Copy(PropertyLayout property, nint source)
    {
        var memory = Create(property);
        Native.Require(Native.Api.CopyValue(property.Address, memory.Address, source), $"Copying {property.Name}");
        return memory;
    }

    public static OwnedMemory CreateStructure(ObjectHandle structure)
    {
        var type = structure.Resolve();
        if (!Native.TryGetType(type, out var data))
        {
            throw new InvalidOperationException("The structure layout could not be read.");
        }

        var address = Allocate(data.Size);
        Initialize(address, Native.Api.InitializeStructure(type, address));
        return new OwnedMemory(new Allocation(address, type, structure, true));
    }

    public static void ReleasePending()
    {
        while (Released.TryDequeue(out var allocation))
        {
            if (Native.Api.ResolveHandle(allocation.Owner) != 0)
            {
                if (allocation.IsStructure)
                {
                    Native.Api.DestroyStructure(allocation.Type, allocation.Address);
                }
                else
                {
                    Native.Api.DestroyValue(allocation.Type, allocation.Address);
                }
            }

            NativeMemory.AlignedFree((void*)allocation.Address);
        }
    }

    private static nint Allocate(long size)
    {
        var length = (nuint)Math.Max(size, 1);
        var address = NativeMemory.AlignedAlloc(length, 16);
        NativeMemory.Clear(address, length);
        return (nint)address;
    }

    private static void Initialize(nint address, int result)
    {
        if (result == 0)
        {
            NativeMemory.AlignedFree((void*)address);
            throw new InvalidOperationException("Initializing Unreal memory failed. The UE4SS log contains the reason.");
        }
    }

    private readonly record struct Allocation(nint Address, nint Type, ObjectHandle Owner, bool IsStructure);
}
