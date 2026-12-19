namespace UE4SS.Input;

public interface IKeyboard
{
    IDisposable Bind(Key key, Action handler) => Bind(key, KeyModifiers.None, handler);

    IDisposable Bind(Key key, KeyModifiers modifiers, Action handler);
}
