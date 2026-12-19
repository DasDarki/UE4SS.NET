using UE4SS.Reflection;

namespace UE4SS.Generator;

internal sealed class PlainStructureWriter(TypeModel model, SourceBuilder source)
{
    public void Write(ModelType type)
    {
        var description = type.Description;
        var alignment = Math.Max(description.Alignment, 1);
        var size = (description.Size + alignment - 1) / alignment * alignment;
        source.Line($"[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = {size})]");
        source.Block($"public partial struct {type.Name}", () =>
        {
            var scope = new NameScope(type.Name, "Equals", "GetHashCode", "GetType", "ToString", "MemberwiseClone", "ReferenceEquals", "Finalize");
            foreach (var property in model.GetSupers(description).Reverse().Append(description).SelectMany(candidate => candidate.Properties ?? []))
            {
                WriteField(property, scope);
            }
        });
    }

    private void WriteField(PropertyDescription property, NameScope scope)
    {
        var name = scope.Add(NameScope.ToMemberName(property.Name));
        var offset = $"[global::System.Runtime.InteropServices.FieldOffset({property.Offset})]";
        if (property.Type.Name != "BoolProperty")
        {
            source.Line($"{offset} public {model.GetType(property.Type, false)} {name};");
            return;
        }

        var storage = scope.Add($"_{name}");
        var mask = property.BoolMask is > 0 and < 255 ? property.BoolMask : 1;
        source.Line($"{offset} private byte {storage};");
        source.Block($"public bool {name}", () =>
        {
            source.Line($"readonly get => ({storage} & {(property.BoolMask is > 0 and < 255 ? mask : 255)}) != 0;");
            source.Line($"set => {storage} = (byte)(({storage} & ~{(property.BoolMask is > 0 and < 255 ? mask : 255)}) | (value ? {mask} : 0));");
        });
    }
}
