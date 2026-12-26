using UE4SS.Objects;
using UE4SS.Runtime;

namespace UE4SS.Delegates;

public readonly ref struct DelegateContext
{
    private readonly nint _signature;
    private readonly nint _parameters;
    private readonly CallbackScope _scope;

    internal DelegateContext(UObject owner, nint signature, nint parameters, CallbackScope scope)
    {
        Owner = owner;
        _signature = signature;
        _parameters = parameters;
        _scope = scope;
    }

    public UObject Owner { get; }

    public T GetArgument<T>(string name)
    {
        var property = PropertyCache.Get(_signature, name);
        return PropertyValue.Read<T>(property, new ValueLocation(_scope, _parameters + property.Offset));
    }

    public void SetArgument<T>(string name, T value)
    {
        var property = PropertyCache.Get(_signature, name);
        PropertyValue.Write(property, _parameters + property.Offset, value);
    }

    public void SetReturnValue<T>(T value)
    {
        var property = PropertyCache.GetFunction(_signature).ReturnValue
            ?? throw new InvalidOperationException("The delegate has no return value.");
        PropertyValue.Write(property, _parameters + property.Offset, value);
    }

    public string Describe()
    {
        var arguments = new List<string>();
        foreach (var parameter in PropertyCache.GetFunction(_signature).Parameters)
        {
            arguments.Add($"{parameter.Name} = {Native.ExportText(parameter.Address, _parameters + parameter.Offset)}");
        }

        return $"({string.Join(", ", arguments)})";
    }
}
