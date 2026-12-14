using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Hooks;

public readonly unsafe ref struct HookContext
{
    private readonly HookFrame* _frame;

    internal HookContext(HookFrame* frame, HookPhase phase)
    {
        _frame = frame;
        Phase = phase;
    }

    public HookPhase Phase { get; }

    public UObject Object => UObject.FromAddress(_frame->Object) ?? throw new InvalidOperationException("The hooked call has no object.");

    public UObject Function => UObject.FromAddress(_frame->Function)!;

    public T GetObject<T>() where T : UObject, IUnrealObject<T> => Object.As<T>();

    public T GetArgument<T>(string name)
    {
        var property = PropertyCache.Get(_frame->Function, name);
        return PropertyValue.Read<T>(property, GetArgumentAddress(property));
    }

    public void SetArgument<T>(string name, T value)
    {
        var property = PropertyCache.Get(_frame->Function, name);
        PropertyValue.Write(property, GetArgumentAddress(property), value);
    }

    public T GetReturnValue<T>() => PropertyValue.Read<T>(GetReturnProperty(), GetReturnAddress());

    public void SetReturnValue<T>(T value) => PropertyValue.Write(GetReturnProperty(), GetReturnAddress(), value);

    private nint GetArgumentAddress(PropertyLayout property)
    {
        var address = Native.Api.GetHookArgument(_frame->Stack, property.Address);
        return address != 0 ? address : throw new InvalidOperationException($"The argument {property.Name} is not available.");
    }

    private PropertyLayout GetReturnProperty() =>
        PropertyCache.GetParameters(_frame->Function).FirstOrDefault(property => property.IsReturnValue)
        ?? throw new InvalidOperationException("The hooked function has no return value.");

    private nint GetReturnAddress()
    {
        if (Phase != HookPhase.After)
        {
            throw new InvalidOperationException("The return value is only available in an after hook.");
        }

        return _frame->Result != 0 ? _frame->Result : throw new InvalidOperationException("The caller discarded the return value.");
    }
}
