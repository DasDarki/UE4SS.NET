using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Hooks;

public readonly unsafe ref struct HookContext
{
    private readonly HookFrame* _frame;
    private readonly CallbackScope _scope;

    internal HookContext(HookFrame* frame, HookPhase phase, CallbackScope scope)
    {
        _frame = frame;
        _scope = scope;
        Phase = phase;
    }

    public HookPhase Phase { get; }

    public UObject Object => UObject.FromAddress(_frame->Object) ?? throw new InvalidOperationException("The hooked call has no object.");

    public UObject Function => UObject.FromAddress(_frame->Function)!;

    public T GetObject<T>() where T : UObject, IUnrealObject<T> => Object.As<T>();

    public T GetArgument<T>(string name)
    {
        var property = PropertyCache.Get(_frame->Function, name);
        return PropertyValue.Read<T>(property, new ValueLocation(_scope, GetArgumentAddress(property)));
    }

    public void SetArgument<T>(string name, T value)
    {
        var property = PropertyCache.Get(_frame->Function, name);
        PropertyValue.Write(property, GetArgumentAddress(property), value);
    }

    public T GetReturnValue<T>() => Phase != HookPhase.After
        ? throw new InvalidOperationException("The return value is only available in an after hook.")
        : PropertyValue.Read<T>(GetReturnProperty(), new ValueLocation(_scope, GetReturnAddress()));

    public void SetReturnValue<T>(T value) => PropertyValue.Write(GetReturnProperty(), GetReturnAddress(), value);

    public void SkipOriginal()
    {
        if (Phase != HookPhase.Before)
        {
            throw new InvalidOperationException("Only a before hook can skip the original function.");
        }

        if (Native.Api.SkipOriginal(_frame->Stack) == 0)
        {
            throw new NotSupportedException("The original function cannot be skipped for this call.");
        }
    }

    public string Describe()
    {
        var function = PropertyCache.GetFunction(_frame->Function);
        var arguments = new List<string>();
        foreach (var parameter in function.Parameters)
        {
            arguments.Add($"{parameter.Name} = {Native.ExportText(parameter.Address, GetArgumentAddress(parameter))}");
        }

        return $"{Object.Name}.{Function.Name}({string.Join(", ", arguments)})";
    }

    private nint GetArgumentAddress(PropertyLayout property)
    {
        var address = Native.Api.GetHookArgument(_frame->Stack, property.Address);
        return address != 0 ? address : throw new InvalidOperationException($"The argument {property.Name} is not available.");
    }

    private PropertyLayout GetReturnProperty() =>
        PropertyCache.GetFunction(_frame->Function).ReturnValue
        ?? throw new InvalidOperationException("The hooked function has no return value.");

    private nint GetReturnAddress() =>
        _frame->Result != 0 ? _frame->Result : throw new InvalidOperationException("The caller discarded the return value.");
}
