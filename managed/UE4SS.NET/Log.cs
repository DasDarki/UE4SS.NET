using UE4SS.Runtime;

namespace UE4SS;

public sealed class Log(string source)
{
    internal static Log Runtime { get; } = new(".NET");

    public void Verbose(string message) => Write(0, message);

    public void Info(string message) => Write(1, message);

    public void Warning(string message) => Write(2, message);

    public void Error(string message) => Write(3, message);

    public void Error(string message, Exception exception) => Write(3, $"{message}: {exception}");

    private unsafe void Write(int level, string message)
    {
        fixed (char* text = $"[{source}] {message}")
        {
            Native.Api.Log(level, text);
        }
    }
}
