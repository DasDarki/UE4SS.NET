using UE4SS.Input;
using Xunit;

namespace UE4SS.Tests;

public sealed class KeyboardTests : IDisposable
{
    private readonly HashSet<int> _pressed = [];
    private readonly Keyboard _keyboard = new(new Log("Test"));
    private bool _hasFocus = true;

    public KeyboardTests()
    {
        FakeEngine.Reset();
        KeyboardDispatcher.IsKeyDown = _pressed.Contains;
        KeyboardDispatcher.HasFocus = () => _hasFocus;
    }

    public void Dispose() => _keyboard.Dispose();

    [Fact]
    public void BindingFiresOncePerPressWithExactModifiers()
    {
        var calls = 0;
        _keyboard.Bind(Key.F9, KeyModifiers.Control, () => calls++);
        KeyboardDispatcher.Poll();

        _pressed.Add((int)Key.F9);
        KeyboardDispatcher.Poll();
        Assert.Equal(0, calls);

        _pressed.Clear();
        KeyboardDispatcher.Poll();
        _pressed.UnionWith([(int)Key.F9, 0x11]);
        KeyboardDispatcher.Poll();
        KeyboardDispatcher.Poll();
        Assert.Equal(1, calls);
    }

    [Fact]
    public void BindingIsSilentWithoutFocusAndAfterDisposal()
    {
        var calls = 0;
        _keyboard.Bind(Key.A, KeyModifiers.None, () => calls++);
        KeyboardDispatcher.Poll();
        _hasFocus = false;
        _pressed.Add((int)Key.A);
        KeyboardDispatcher.Poll();
        _pressed.Clear();
        _hasFocus = true;
        KeyboardDispatcher.Poll();
        _keyboard.Dispose();
        _pressed.Add((int)Key.A);
        KeyboardDispatcher.Poll();

        Assert.Equal(0, calls);
    }
}
