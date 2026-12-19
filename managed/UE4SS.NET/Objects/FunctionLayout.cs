using UE4SS.Runtime;

namespace UE4SS.Objects;

internal sealed unsafe class FunctionLayout
{
    private FunctionLayout(PropertyLayout[] properties, int size)
    {
        Parameters = [.. properties.Where(property => !property.IsReturnValue)];
        ReturnValue = properties.FirstOrDefault(property => property.IsReturnValue);
        Size = size;
    }

    public PropertyLayout[] Parameters { get; }

    public PropertyLayout? ReturnValue { get; }

    public int Size { get; }

    public static FunctionLayout Create(nint function, ObjectHandle handle)
    {
        var properties = Native.GetProperties(function)
            .Select(property => PropertyLayout.Create(Native.GetProperty(property), handle))
            .Where(property => property.IsParameter)
            .ToArray();
        return new FunctionLayout(properties, Native.Api.GetParametersSize(function));
    }
}
