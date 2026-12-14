using System.Text.Json;

namespace UE4SS.Runtime;

internal sealed record ModManifest(string Name, string Assembly, string[]? Dependencies = null, bool Enabled = true)
{
    public const string FileName = "mod.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static ModManifest Read(string path) =>
        JsonSerializer.Deserialize<ModManifest>(File.ReadAllText(path), Options)
        ?? throw new InvalidDataException($"{path} is empty.");
}
