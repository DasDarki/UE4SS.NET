using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Interop;

public static unsafe class NativeArray
{
    public static UnrealStruct Append(nint address, string structPath)
    {
        GameThread.VerifyAccess();
        var type = Native.FindObject(structPath);
        if (type == 0 || !Native.TryGetType(type, out var data))
        {
            throw new InvalidOperationException($"{structPath} is not loaded.");
        }

        var array = (RawArray*)address;
        if (array->Count == array->Capacity)
        {
            Grow(array, data.Size);
        }

        var element = array->Data + (nint)array->Count * data.Size;
        Native.Require(Native.Api.InitializeStructure(type, element), $"Initializing {structPath}");
        array->Count++;
        return new UnrealStruct(new StructLocation(ValueLocation.FromAddress(element), Native.Api.GetHandle(type)));
    }

    private static void Grow(RawArray* array, int elementSize)
    {
        var capacity = array->Capacity + 1;
        var memory = Native.Api.ReallocateMemory(array->Data, (long)capacity * elementSize);
        if (memory == 0)
        {
            throw new InvalidOperationException("The array could not grow. The UE4SS log contains the reason.");
        }

        array->Data = memory;
        array->Capacity = capacity;
    }
}
