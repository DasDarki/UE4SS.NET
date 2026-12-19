namespace UE4SS.Generator;

internal static class Flags
{
    public const uint PlainStructure = 0x2000;
    public const uint StaticFunction = 0x2000;
    public const uint DelegateFunction = 0x100000;
    public const ulong ConstantParameter = 0x2;
    public const ulong OutParameter = 0x100;
    public const ulong ReturnParameter = 0x400;
    public const ulong ReferenceParameter = 0x8000000;
}
