namespace UE4SS.Objects;

public sealed class Ref<T> : IReference
{
    public Ref()
    {
    }

    public Ref(T value)
    {
        Value = value;
        HasInitialValue = true;
    }

    public T Value { get; set; } = default!;

    internal bool HasInitialValue { get; }

    bool IReference.HasInitialValue => HasInitialValue;

    void IReference.Write(PropertyLayout property, nint address) => PropertyValue.Write(property, address, Value);

    void IReference.Read(PropertyLayout property, nint address) => Value = PropertyValue.ReadCopy<T>(property, address);
}

internal interface IReference
{
    bool HasInitialValue { get; }

    void Write(PropertyLayout property, nint address);

    void Read(PropertyLayout property, nint address);
}
