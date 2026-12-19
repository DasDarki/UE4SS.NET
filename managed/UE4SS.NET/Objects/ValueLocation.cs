namespace UE4SS.Objects;

public readonly struct ValueLocation
{
    private readonly IMemoryOwner? _owner;
    private readonly nint _offset;

    internal ValueLocation(IMemoryOwner? owner, nint offset)
    {
        _owner = owner;
        _offset = offset;
    }

    internal nint Address => _owner is null ? _offset : _owner.Address + _offset;

    internal static ValueLocation FromAddress(nint address) => new(null, address);
}

public readonly struct StructLocation
{
    internal StructLocation(ValueLocation value, ObjectHandle structure)
    {
        Value = value;
        Structure = structure;
    }

    internal ValueLocation Value { get; }

    internal ObjectHandle Structure { get; }
}
