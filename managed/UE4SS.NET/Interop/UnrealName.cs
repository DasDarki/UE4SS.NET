using UE4SS.Runtime;

namespace UE4SS.Interop;

public static unsafe class UnrealName
{
    public static long Create(string text)
    {
        long name = 0;
        Native.SetString(StringKind.NameValue, (nint)(&name), text);
        return name;
    }

    public static string GetText(long name) => Native.GetString(StringKind.NameValue, (nint)(&name));
}
