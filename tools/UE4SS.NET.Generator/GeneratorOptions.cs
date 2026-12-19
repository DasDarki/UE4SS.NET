using System.Text.Json;

namespace UE4SS.Generator;

public sealed record GeneratorOptions(string Dump, string Output, string Namespace, string[] Packages)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static GeneratorOptions Read(string path)
    {
        var options = JsonSerializer.Deserialize<GeneratorOptions>(File.ReadAllText(path), SerializerOptions)
            ?? throw new InvalidDataException($"{path} is empty.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        return options with
        {
            Dump = Path.GetFullPath(options.Dump, directory),
            Output = Path.GetFullPath(options.Output, directory)
        };
    }

    public bool Includes(string typePath) => Packages.Any(package =>
        package.EndsWith('/') ? typePath.StartsWith(package, StringComparison.Ordinal) : typePath.StartsWith(package + ".", StringComparison.Ordinal));
}
