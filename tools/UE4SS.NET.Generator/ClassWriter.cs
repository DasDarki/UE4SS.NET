using UE4SS.Objects;
using UE4SS.Reflection;

namespace UE4SS.Generator;

internal sealed class ClassWriter(TypeModel model, SourceBuilder source)
{
    private const string FunctionsClass = "Functions";

    private static readonly string[] ObjectMembers = GetMemberNames(typeof(UObject));
    private static readonly string[] StructureMembers = GetMemberNames(typeof(UnrealStruct));

    public void WriteClass(ModelType type)
    {
        var description = type.Description;
        var baseType = model.GetClassType(description.Super);
        var contract = $"global::UE4SS.Objects.IUnrealObject<{type.Name}>";
        source.Block($"public partial class {type.Name}(global::UE4SS.Objects.ObjectHandle handle) : {baseType}(handle), {contract}", () =>
        {
            source.Line($"static string {contract}.ClassPath => {SourceBuilder.Literal(description.Path)};");
            source.Line();
            source.Line($"static {type.Name} {contract}.Create(global::UE4SS.Objects.ObjectHandle handle) => new(handle);");
            var scope = new NameScope([.. ObjectMembers, type.Name, FunctionsClass]);
            WriteProperties(description, scope);
            WriteFunctions(type, scope);
        });
    }

    public void WriteStructure(ModelType type)
    {
        var description = type.Description;
        var contract = $"global::UE4SS.Objects.IUnrealStruct<{type.Name}>";
        var baseType = model.GetStructureBase(description);
        source.Block($"public partial class {type.Name}(global::UE4SS.Objects.StructLocation location) : {baseType}(location), {contract}", () =>
        {
            source.Line($"static string {contract}.StructPath => {SourceBuilder.Literal(description.Path)};");
            source.Line();
            source.Line($"static {type.Name} {contract}.Create(global::UE4SS.Objects.StructLocation location) => new(location);");
            var scope = new NameScope([.. StructureMembers, type.Name]);
            foreach (var super in model.GetSupers(description).Where(model.IsPlain))
            {
                WriteProperties(super, scope);
            }

            WriteProperties(description, scope);
        });
    }

    private void WriteProperties(TypeDescription type, NameScope scope)
    {
        foreach (var property in type.Properties ?? [])
        {
            if (model.GetType(property.Type, false) is not { } propertyType)
            {
                continue;
            }

            var name = SourceBuilder.Literal(property.Name);
            source.Line();
            if (property.Dimension > 1)
            {
                var member = NameScope.ToMemberName(property.Name);
                source.Line($"public {propertyType} {scope.Add("Get" + member)}(int index) => Get<{propertyType}>({name}, index);");
                if (!TypeModel.IsContainer(property.Type))
                {
                    source.Line();
                    source.Line($"public void {scope.Add("Set" + member)}(int index, {propertyType} value) => Set({name}, value, index);");
                }

                continue;
            }

            var propertyName = scope.Add(NameScope.ToMemberName(property.Name));
            if (TypeModel.IsContainer(property.Type))
            {
                source.Line($"public {propertyType} {propertyName} => Get<{propertyType}>({name});");
                continue;
            }

            source.Block($"public {propertyType} {propertyName}", () =>
            {
                source.Line($"get => Get<{propertyType}>({name});");
                source.Line($"set => Set({name}, value);");
            });
        }
    }

    private void WriteFunctions(ModelType type, NameScope scope)
    {
        var functions = (type.Description.Functions ?? [])
            .Where(function => (function.Flags & Flags.DelegateFunction) == 0)
            .ToArray();
        var inherited = model.GetSupers(type.Description)
            .SelectMany(super => super.Functions ?? [])
            .Select(function => function.Name)
            .ToHashSet();
        foreach (var function in functions.Where(function => !inherited.Contains(function.Name) && !function.Name.StartsWith("ExecuteUbergraph", StringComparison.Ordinal)))
        {
            WriteFunction(type, function, scope);
        }

        if (functions.Length == 0)
        {
            return;
        }

        source.Line();
        source.Block($"public static new class {FunctionsClass}", () =>
        {
            var names = new NameScope(FunctionsClass, "Equals", "GetHashCode", "GetType", "ToString", "MemberwiseClone", "ReferenceEquals", "Finalize");
            foreach (var function in functions)
            {
                source.Line($"public const string {names.Add(NameScope.ToTypeName(function.Name))} = {SourceBuilder.Literal($"{type.Description.Path}:{function.Name}")};");
            }
        });
    }

    private void WriteFunction(ModelType type, FunctionDescription function, NameScope scope)
    {
        var returnProperty = function.Parameters.Find(parameter => (parameter.Flags & Flags.ReturnParameter) != 0);
        var returnType = returnProperty is null ? "void" : model.GetType(returnProperty.Type, true);
        var parameterNames = new NameScope("result");
        var parameters = function.Parameters
            .Where(parameter => parameter != returnProperty)
            .Select(parameter => CreateParameter(parameter, parameterNames))
            .ToArray();
        if (returnType is null || parameters.Any(parameter => parameter is null))
        {
            return;
        }

        var isStatic = (function.Flags & Flags.StaticFunction) != 0;
        var signature = string.Join(", ", parameters.Select(parameter => $"{parameter!.Modifier}{parameter.Type} {parameter.Name}"));
        var name = scope.Add(NameScope.ToMemberName(function.Name));
        var target = isStatic ? $"GetDefault<{type.Name}>()." : "";
        var call = returnProperty is null ? "Call" : $"Call<{returnType}>";
        var arguments = string.Concat(parameters.Select(parameter => $", {parameter!.Argument}"));
        var invocation = $"{target}{call}({SourceBuilder.Literal(function.Name)}{arguments})";
        var header = $"public {(isStatic ? "static " : "")}{returnType} {name}({signature})";
        var references = parameters.Where(parameter => parameter!.Modifier.Length > 0).ToArray();
        source.Line();
        if (references.Length == 0)
        {
            source.Line($"{header} => {invocation};");
            return;
        }

        source.Block(header, () =>
        {
            foreach (var reference in references)
            {
                var initialValue = reference!.Modifier == "ref " ? reference.Name : "";
                source.Line($"var {reference.Argument} = new global::UE4SS.Objects.Ref<{reference.Type}>({initialValue});");
            }

            source.Line(returnProperty is null ? $"{invocation};" : $"var result = {invocation};");
            foreach (var reference in references)
            {
                source.Line($"{reference!.Name} = {reference.Argument}.Value;");
            }

            if (returnProperty is not null)
            {
                source.Line("return result;");
            }
        });
    }

    private Parameter? CreateParameter(PropertyDescription property, NameScope scope)
    {
        var isOutput = (property.Flags & Flags.OutParameter) != 0 && (property.Flags & Flags.ConstantParameter) == 0;
        if (property.Dimension > 1 || model.GetType(property.Type, true) is not { } type)
        {
            return null;
        }

        var name = scope.Add(NameScope.ToParameterName(property.Name));
        if (isOutput)
        {
            var modifier = (property.Flags & Flags.ReferenceParameter) != 0 ? "ref " : "out ";
            return new Parameter(modifier, type, name, scope.Add(name.TrimStart('@') + "Reference"));
        }

        return new Parameter("", GetInputType(property.Type, type), name, $"(object?){name}");
    }

    private string GetInputType(PropertyTypeDescription property, string snapshotType) => property.Name switch
    {
        "ArrayProperty" or "SetProperty" => $"global::System.Collections.Generic.IEnumerable<{snapshotType[..^2]}>",
        "MapProperty" => snapshotType.Replace("Collections.Generic.Dictionary<", "Collections.Generic.IReadOnlyDictionary<"),
        _ => snapshotType
    };

    private static string[] GetMemberNames(Type type) =>
        [.. type.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy).Select(member => member.Name).Distinct()];

    private sealed record Parameter(string Modifier, string Type, string Name, string Argument);
}
