using System.Text.RegularExpressions;
using UE4SS.Runtime;
using Xunit;

namespace UE4SS.Tests;

public sealed partial class NativeApiTests
{
    [Theory]
    [InlineData("NativeApi", typeof(NativeApi), 2)]
    [InlineData("ManagedApi", typeof(ManagedApi), 0)]
    public void ManagedFieldsFollowTheNativeOrder(string name, Type type, int leadingFields)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../native/src/NativeApi.hpp"));
        var header = File.ReadAllText(path);
        var start = header.IndexOf($"struct {name}\n", StringComparison.Ordinal);
        var native = FunctionPointer().Matches(header[start..header.IndexOf("};", start, StringComparison.Ordinal)])
            .Select(match => match.Groups[1].Value.Replace("_", ""))
            .Select(function => function == "gettype" ? "gettypedata" : function);
        var managed = type.GetFields()
            .Where(field => !field.IsLiteral)
            .OrderBy(field => field.MetadataToken)
            .Skip(leadingFields)
            .Select(field => field.Name.ToLowerInvariant());

        Assert.Equal(native, managed);
    }

    [GeneratedRegex(@"\(\*(\w+)\)")]
    private static partial Regex FunctionPointer();
}
