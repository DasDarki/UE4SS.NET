using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using UE4SS.Objects;

namespace UE4SS.Interop;

public static unsafe class NativeCode
{
    private const int HeaderSize = 4096;
    private const byte CallInstruction = 0xE8;
    private const int CallInstructionSize = 5;

    public static nint FindFunction(string pattern)
    {
        var matches = FindAll(pattern);
        return matches.Count == 1
            ? matches[0]
            : throw new EntryPointNotFoundException($"The pattern matches {matches.Count} places instead of one. The game version may not be supported.");
    }

    public static IReadOnlyList<nint> FindAll(string pattern)
    {
        var signature = new SignaturePattern(pattern);
        var module = NativeLibrary.GetMainProgramHandle();
        using var headers = new PEReader((byte*)module, HeaderSize, isLoadedImage: true);
        return
        [
            .. headers.PEHeaders.SectionHeaders
                .Where(section => section.SectionCharacteristics.HasFlag(SectionCharacteristics.MemExecute))
                .SelectMany(section => signature
                    .FindAll(new ReadOnlySpan<byte>((byte*)module + section.VirtualAddress, section.VirtualSize))
                    .Select(offset => module + section.VirtualAddress + offset))
        ];
    }

    public static nint GetCallTarget(nint instruction) =>
        *(byte*)instruction == CallInstruction
            ? instruction + CallInstructionSize + *(int*)(instruction + 1)
            : throw new ArgumentException("There is no direct call at this address.", nameof(instruction));

    public static nint GetAddress(UnrealStruct structure) => structure.Address;
}
