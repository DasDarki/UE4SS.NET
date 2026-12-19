using System.Runtime.InteropServices;
using UE4SS.Runtime;

namespace UE4SS.Objects;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct ObjectHandle(int Index, int SerialNumber)
{
    internal unsafe nint Resolve()
    {
        var address = Native.Api.ResolveHandle(this);
        return address != 0 ? address : throw new StaleObjectException();
    }
}
