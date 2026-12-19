using UE4SS.Reflection;

namespace UE4SS.Generator;

internal sealed record ModelType(TypeDescription Description, string Namespace, string Name)
{
    public string FullName => $"global::{Namespace}.{Name}";
}

internal sealed class TypeModel
{
    public const string ObjectType = "global::UE4SS.Objects.UObject";
    public const string StructureType = "global::UE4SS.Objects.UnrealStruct";
    private const string ObjectPath = "/Script/CoreUObject.Object";

    private readonly Dictionary<string, TypeDescription> _all;
    private readonly Dictionary<string, ModelType> _types = [];
    private readonly Dictionary<string, int> _enumerationSizes = [];
    private readonly Dictionary<string, bool> _plainStructures = [];

    private TypeModel(Dictionary<string, TypeDescription> all) => _all = all;

    public IReadOnlyCollection<ModelType> Types => _types.Values;

    public static TypeModel Create(TypeDump dump, GeneratorOptions options)
    {
        var model = new TypeModel(dump.Types.DistinctBy(type => type.Path).ToDictionary(type => type.Path));
        model.CollectEnumerationSizes();
        var included = model.CollectTypes(options);
        var scopes = new Dictionary<string, NameScope>();
        foreach (var path in included.Order(StringComparer.Ordinal))
        {
            var description = model._all[path];
            var typeNamespace = GetNamespace(path, options.Namespace);
            if (!scopes.TryGetValue(typeNamespace, out var scope))
            {
                scopes[typeNamespace] = scope = new NameScope();
            }

            var name = scope.Add(NameScope.ToTypeName(path[(path.LastIndexOfAny(['.', ':']) + 1)..]));
            model._types[path] = new ModelType(description, typeNamespace, name);
        }

        return model;
    }

    public IEnumerable<TypeDescription> GetSupers(TypeDescription type)
    {
        for (var super = type.Super; super is not null && _all.TryGetValue(super, out var description); super = description.Super)
        {
            yield return description;
        }
    }

    public string GetClassType(string? path)
    {
        while (path is not null && path != ObjectPath)
        {
            if (_types.TryGetValue(path, out var type) && type.Description.Kind == TypeKind.Class)
            {
                return type.FullName;
            }

            path = _all.GetValueOrDefault(path)?.Super;
        }

        return ObjectType;
    }

    public string GetStructureBase(TypeDescription type)
    {
        var super = GetSupers(type).FirstOrDefault(candidate => _types.ContainsKey(candidate.Path) && !IsPlain(candidate));
        return super is null ? StructureType : _types[super.Path].FullName;
    }

    public int GetEnumerationSize(string path) => _enumerationSizes.GetValueOrDefault(path, 1);

    public bool IsPlain(TypeDescription structure)
    {
        if (_plainStructures.TryGetValue(structure.Path, out var known))
        {
            return known;
        }

        var isPlain = (structure.Flags & Flags.PlainStructure) != 0
            && structure.Size > 0
            && GetSupers(structure).Prepend(structure).SelectMany(type => type.Properties ?? []).All(IsPlainField);
        _plainStructures[structure.Path] = isPlain;
        return isPlain;
    }

    public string? GetType(PropertyTypeDescription type, bool isSnapshot)
    {
        switch (type.Name)
        {
            case "BoolProperty":
                return "bool";
            case "StrProperty" or "NameProperty" or "TextProperty" or "SoftObjectProperty" or "SoftClassProperty":
                return "string";
            case "ByteProperty" when type.Reference is null:
                return "byte";
            case "ByteProperty" or "EnumProperty":
                return type.Reference is not null && _types.TryGetValue(type.Reference, out var enumeration) ? enumeration.FullName : null;
            case "StructProperty":
                return type.Reference is not null && _types.TryGetValue(type.Reference, out var structure) ? structure.FullName : StructureType;
            case "ObjectProperty" or "ObjectPtrProperty" or "WeakObjectProperty" or "InterfaceProperty":
                return GetClassType(type.Reference) + "?";
            case "ClassProperty" or "ClassPtrProperty":
                return ObjectType + "?";
            case "ArrayProperty" or "SetProperty":
                var element = type.Element is null ? null : GetType(type.Element, isSnapshot);
                var container = type.Name == "ArrayProperty" ? "UnrealArray" : "UnrealSet";
                return element is null ? null : isSnapshot ? $"{element}[]" : $"global::UE4SS.Objects.{container}<{element}>";
            case "MapProperty":
                var key = type.Element is null ? null : GetType(type.Element, isSnapshot)?.TrimEnd('?');
                var value = type.Value is null ? null : GetType(type.Value, isSnapshot);
                return key is null || value is null ? null : isSnapshot
                    ? $"global::System.Collections.Generic.Dictionary<{key}, {value}>"
                    : $"global::UE4SS.Objects.UnrealMap<{key}, {value}>";
            default:
                return GetPrimitive(type.Name);
        }
    }

    public static bool IsContainer(PropertyTypeDescription type) => type.Name is "ArrayProperty" or "SetProperty" or "MapProperty";

    private static string? GetPrimitive(string propertyType) => propertyType switch
    {
        "FloatProperty" => "float",
        "DoubleProperty" => "double",
        "Int8Property" => "sbyte",
        "Int16Property" => "short",
        "IntProperty" => "int",
        "Int64Property" => "long",
        "UInt16Property" => "ushort",
        "UInt32Property" => "uint",
        "UInt64Property" => "ulong",
        _ => null
    };

    private static int GetPrimitiveSize(string? propertyType) => propertyType switch
    {
        "Int16Property" or "UInt16Property" => 2,
        "IntProperty" or "UInt32Property" => 4,
        "Int64Property" or "UInt64Property" => 8,
        _ => 1
    };

    private static string GetNamespace(string path, string root)
    {
        const string scriptPrefix = "/Script/";
        if (!path.StartsWith(scriptPrefix, StringComparison.Ordinal))
        {
            return $"{root}.Blueprints";
        }

        var package = path[scriptPrefix.Length..path.IndexOf('.')];
        return $"{root}.{NameScope.ToTypeName(package.Replace('/', '_'))}";
    }

    private bool IsPlainField(PropertyDescription property)
    {
        if (property.Dimension > 1)
        {
            return false;
        }

        return property.Type.Name switch
        {
            "BoolProperty" => true,
            "ByteProperty" when property.Type.Reference is null => true,
            "ByteProperty" or "EnumProperty" => property.Type.Reference is not null && _all.ContainsKey(property.Type.Reference),
            "StructProperty" => property.Type.Reference is not null && _all.TryGetValue(property.Type.Reference, out var structure) && IsPlain(structure),
            _ => GetPrimitive(property.Type.Name) is not null
        };
    }

    private HashSet<string> CollectTypes(GeneratorOptions options)
    {
        var included = new HashSet<string>();
        var pending = new Queue<string>(_all.Keys.Where(options.Includes));
        while (pending.TryDequeue(out var path))
        {
            if (path == ObjectPath || !_all.TryGetValue(path, out var type) || !included.Add(path))
            {
                continue;
            }

            if (type.Super is not null)
            {
                pending.Enqueue(type.Super);
            }

            var parameters = (type.Functions ?? []).SelectMany(function => function.Parameters);
            foreach (var reference in (type.Properties ?? []).Concat(parameters).SelectMany(property => GetValueReferences(property.Type)))
            {
                pending.Enqueue(reference);
            }
        }

        return included;
    }

    private void CollectEnumerationSizes()
    {
        foreach (var type in _all.Values)
        {
            var parameters = (type.Functions ?? []).SelectMany(function => function.Parameters);
            foreach (var property in (type.Properties ?? []).Concat(parameters))
            {
                CollectEnumerationSize(property.Type);
            }
        }
    }

    private void CollectEnumerationSize(PropertyTypeDescription? type)
    {
        if (type is null)
        {
            return;
        }

        if (type is { Name: "EnumProperty", Reference: not null })
        {
            _enumerationSizes[type.Reference] = GetPrimitiveSize(type.Element?.Name);
            return;
        }

        CollectEnumerationSize(type.Element);
        CollectEnumerationSize(type.Value);
    }

    private static IEnumerable<string> GetValueReferences(PropertyTypeDescription? type)
    {
        if (type is null)
        {
            return [];
        }

        IEnumerable<string> own = type.Name is "StructProperty" or "EnumProperty" or "ByteProperty" && type.Reference is not null ? [type.Reference] : [];
        return own.Concat(GetValueReferences(type.Element)).Concat(GetValueReferences(type.Value));
    }
}
