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
    TextValue = 7,
    ObjectClassName = 8
}

internal enum PropertyLink
{
    ArrayElement = 0,
    SetElement = 1,
    MapKey = 2,
    MapValue = 3,
    Structure = 4,
    Enumeration = 5,
    ObjectClass = 6,
    MetaClass = 7,
    Signature = 8,
    EnumerationValue = 9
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
internal struct TypeData
{
    public int Kind;
    public int Size;
    public int Alignment;
    public uint Flags;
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
    public const int ExpectedAbiVersion = 4;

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
    public delegate* unmanaged<nint, int, delegate* unmanaged<nint, nint, void>, nint, void> VisitProperties;
    public delegate* unmanaged<nint, PropertyData*, int> GetProperty;
    public delegate* unmanaged<nint, int> GetParametersSize;
    public delegate* unmanaged<nint, nint, void> InitializeParameters;
    public delegate* unmanaged<nint, nint, void> DestroyParameters;
    public delegate* unmanaged<nint, nint, nint, int> ProcessEvent;
    public delegate* unmanaged<nint, nint, nint> GetHookArgument;
    public delegate* unmanaged<nint, long, int> RegisterHook;
    public delegate* unmanaged<long, void> UnregisterHook;
    public delegate* unmanaged<nint, int> SkipOriginal;
    public delegate* unmanaged<nint, nint> GetOuter;
    public delegate* unmanaged<nint, nint> GetSuper;
    public delegate* unmanaged<nint, nint> GetDefaultObject;
    public delegate* unmanaged<nint, nint, nint> ConstructObject;
    public delegate* unmanaged<nint, TypeData*, int> GetTypeData;
    public delegate* unmanaged<delegate* unmanaged<nint, nint, void>, nint, void> VisitTypes;
    public delegate* unmanaged<nint, delegate* unmanaged<nint, nint, void>, nint, void> VisitFunctions;
    public delegate* unmanaged<nint, delegate* unmanaged<char*, long, nint, void>, nint, void> VisitEnumeration;
    public delegate* unmanaged<nint, PropertyLink, nint> GetPropertyLink;
    public delegate* unmanaged<nint, nint, int> InitializeValue;
    public delegate* unmanaged<nint, nint, void> DestroyValue;
    public delegate* unmanaged<nint, nint, nint, int> CopyValue;
    public delegate* unmanaged<nint, nint, int> InitializeStructure;
    public delegate* unmanaged<nint, nint, void> DestroyStructure;
    public delegate* unmanaged<nint, nint, nint, int> CopyStructure;
    public delegate* unmanaged<nint, nint, char*, int, int> ExportText;
    public delegate* unmanaged<nint, nint, char*, int> ImportText;
    public delegate* unmanaged<nint, nint, int, int> ArrayResize;
    public delegate* unmanaged<nint, nint, int, int, int> ArrayInsert;
    public delegate* unmanaged<nint, nint, int, int, int> ArrayRemove;
    public delegate* unmanaged<nint, nint, int> ContainerCount;
    public delegate* unmanaged<nint, nint, int> ContainerCapacity;
    public delegate* unmanaged<nint, nint, int, nint> ContainerElement;
    public delegate* unmanaged<nint, nint, int, nint> ContainerValue;
    public delegate* unmanaged<nint, nint, nint, int> ContainerFind;
    public delegate* unmanaged<nint, nint, nint, nint, int> ContainerAdd;
    public delegate* unmanaged<nint, nint, int, int> ContainerRemove;
    public delegate* unmanaged<nint, nint, int> ContainerClear;
    public delegate* unmanaged<nint, long, int> WatchClass;
    public delegate* unmanaged<long, void> UnwatchClass;
    public delegate* unmanaged<long, nint> CreateReceiver;
    public delegate* unmanaged<nint, void> ReleaseReceiver;
    public delegate* unmanaged<nint, nint, nint, nint, int> BindDelegate;
    public delegate* unmanaged<nint, nint, nint, nint, int> UnbindDelegate;
    public delegate* unmanaged<nint, long, nint> ReallocateMemory;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ManagedApi
{
    public delegate* unmanaged<float, void> Tick;
    public delegate* unmanaged<long, int, HookFrame*, void> Hook;
    public delegate* unmanaged<void> Shutdown;
    public delegate* unmanaged<long, nint, void> ObjectCreated;
    public delegate* unmanaged<long, nint, void> DelegateInvoked;
}
