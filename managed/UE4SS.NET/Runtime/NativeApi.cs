using System.Runtime.InteropServices;
using UE4SS.Objects;

namespace UE4SS.Runtime;

internal enum StringKind
{
    ObjectName = 0,
    ObjectPath = 1,
    ObjectFullName = 2,
    PropertyName = 3,
    PropertyTypeName = 4,
    StringValue = 5,
    NameValue = 6,
    TextValue = 7
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyData
{
    public nint Property;
    public ulong Flags;
    public int Offset;
    public int ElementSize;
    public int ArrayDimension;
    public int BoolByteOffset;
    public int BoolFieldMask;
    public int BoolByteMask;
}

[StructLayout(LayoutKind.Sequential)]
internal struct HookFrame
{
    public nint Object;
    public nint Function;
    public nint Stack;
    public nint Result;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeApi
{
    public const int ExpectedAbiVersion = 1;

    public int AbiVersion;
    public int Size;
    public delegate* unmanaged<int, char*, void> Log;
    public delegate* unmanaged<char*, nint> FindObject;
    public delegate* unmanaged<char*, nint> FindFirstOf;
    public delegate* unmanaged<char*, delegate* unmanaged<nint, nint, void>, nint, void> FindAllOf;
    public delegate* unmanaged<nint, ObjectHandle> GetHandle;
    public delegate* unmanaged<ObjectHandle, nint> ResolveHandle;
    public delegate* unmanaged<StringKind, nint, char*, int, int> GetString;
    public delegate* unmanaged<StringKind, nint, char*, int> SetString;
    public delegate* unmanaged<nint, nint> GetClass;
    public delegate* unmanaged<nint, nint, int> IsA;
    public delegate* unmanaged<nint, char*, nint> FindFunction;
    public delegate* unmanaged<nint, char*, PropertyData*, int> FindProperty;
    public delegate* unmanaged<nint, delegate* unmanaged<nint, nint, void>, nint, void> VisitProperties;
    public delegate* unmanaged<nint, PropertyData*, int> GetProperty;
    public delegate* unmanaged<nint, int> GetParametersSize;
    public delegate* unmanaged<nint, nint, void> InitializeParameters;
    public delegate* unmanaged<nint, nint, void> DestroyParameters;
    public delegate* unmanaged<nint, nint, nint, int> ProcessEvent;
    public delegate* unmanaged<nint, nint, nint> GetHookArgument;
    public delegate* unmanaged<nint, long, int> RegisterHook;
    public delegate* unmanaged<long, void> UnregisterHook;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ManagedApi
{
    public delegate* unmanaged<float, void> Tick;
    public delegate* unmanaged<long, int, HookFrame*, void> Hook;
    public delegate* unmanaged<void> Shutdown;
}
