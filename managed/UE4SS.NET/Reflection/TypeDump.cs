using System.Text.Json;
using System.Text.Json.Serialization;

namespace UE4SS.Reflection;

public sealed record TypeDump(int Version, List<TypeDescription> Types)
{
    public const int CurrentVersion = 1;

    public static TypeDump Read(string path)
    {
        using var stream = File.OpenRead(path);
        var dump = JsonSerializer.Deserialize(stream, TypeDumpContext.Default.TypeDump) ?? throw new InvalidDataException($"{path} is empty.");
        return dump.Version == CurrentVersion ? dump : throw new InvalidDataException($"{path} has the unsupported version {dump.Version}.");
    }

    public void Write(string path)
    {
        var temporaryPath = path + ".tmp";
        using (var stream = File.Create(temporaryPath))
        {
            JsonSerializer.Serialize(stream, this, TypeDumpContext.Default.TypeDump);
        }

        File.Move(temporaryPath, path, true);
    }
}

public sealed record TypeDescription(
    TypeKind Kind,
    string Path,
    string? Super = null,
    int Size = 0,
    int Alignment = 0,
    uint Flags = 0,
    List<PropertyDescription>? Properties = null,
    List<FunctionDescription>? Functions = null,
    List<EnumerationValue>? Values = null);

public sealed record FunctionDescription(string Name, uint Flags, List<PropertyDescription> Parameters);

public sealed record PropertyDescription(string Name, PropertyTypeDescription Type, ulong Flags, int Offset, int Size, int Dimension, int BoolMask = 0);

public sealed record PropertyTypeDescription(
    string Name,
    string? Reference = null,
    PropertyTypeDescription? Element = null,
    PropertyTypeDescription? Value = null);

public sealed record EnumerationValue(string Name, long Value);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(TypeDump))]
internal sealed partial class TypeDumpContext : JsonSerializerContext;
