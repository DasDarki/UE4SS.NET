using System.Runtime.InteropServices;

namespace UE4SS.Objects;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct ObjectHandle(int Index, int SerialNumber);
