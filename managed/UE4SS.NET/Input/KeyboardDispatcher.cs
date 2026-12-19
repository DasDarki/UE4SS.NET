using System.Runtime.InteropServices;

namespace UE4SS.Input;

internal static partial class KeyboardDispatcher
{
    private const int ShiftKey = 0x10;
    private const int ControlKey = 0x11;
    private const int AltKey = 0x12;

    private static readonly Lock Gate = new();
    private static KeyBinding[] _bindings = [];

    public static Func<int, bool> IsKeyDown { get; set; } = key => (GetAsyncKeyState(key) & 0x8000) != 0;

    public static Func<bool> HasFocus { get; set; } = IsGameInForeground;

    public static void Add(KeyBinding binding)
    {
        lock (Gate)
        {
            _bindings = [.. _bindings, binding];
        }
    }

    public static void Remove(KeyBinding binding)
    {
        lock (Gate)
        {
            _bindings = [.. _bindings.Where(candidate => candidate != binding)];
        }
    }

    public static void Poll()
    {
        var bindings = Volatile.Read(ref _bindings);
        if (bindings.Length == 0)
        {
            return;
        }

        var hasFocus = HasFocus();
        var modifiers = hasFocus ? GetModifiers() : KeyModifiers.None;
        foreach (var binding in bindings)
        {
            var isDown = hasFocus && IsKeyDown((int)binding.Key);
            var wasDown = binding.WasDown;
            binding.WasDown = isDown;
            if (isDown && !wasDown && modifiers == binding.Modifiers)
            {
                binding.Invoke();
            }
        }
    }

    private static KeyModifiers GetModifiers() =>
        (IsKeyDown(ShiftKey) ? KeyModifiers.Shift : 0)
        | (IsKeyDown(ControlKey) ? KeyModifiers.Control : 0)
        | (IsKeyDown(AltKey) ? KeyModifiers.Alt : 0);

    private static bool IsGameInForeground()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var processId);
        return processId == Environment.ProcessId;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int processId);
}
