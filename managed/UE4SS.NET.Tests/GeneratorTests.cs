using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using UE4SS.Generator;
using UE4SS.Objects;
using UE4SS.Reflection;
using Xunit;
using TypeKind = UE4SS.Reflection.TypeKind;

namespace UE4SS.Tests;

public sealed class GeneratorTests
{
    private const ulong Parameter = 0x80;
    private const ulong Output = 0x180;
    private const ulong Result = 0x580;
    private const uint PlainStructure = 0x2000;
    private const uint StaticFunction = 0x2000;

    private static readonly PropertyTypeDescription Int = new("IntProperty");
    private static readonly PropertyTypeDescription Text = new("StrProperty");
    private static readonly PropertyTypeDescription Vector = new("StructProperty", "/Script/CoreUObject.Vector");
    private static readonly PropertyTypeDescription Item = new("StructProperty", "/Script/Game.Item");
    private static readonly PropertyTypeDescription Mood = new("EnumProperty", "/Script/Game.EMood", new PropertyTypeDescription("IntProperty"));

    private static readonly TypeDump Dump = new(TypeDump.CurrentVersion,
    [
        new TypeDescription(TypeKind.Class, "/Script/CoreUObject.Object"),
        new TypeDescription(TypeKind.Structure, "/Script/CoreUObject.Vector", Size: 24, Alignment: 8, Flags: PlainStructure, Properties:
        [
            Property("X", new PropertyTypeDescription("DoubleProperty"), 0, 8),
            Property("Y", new PropertyTypeDescription("DoubleProperty"), 8, 8),
            Property("Z", new PropertyTypeDescription("DoubleProperty"), 16, 8)
        ]),
        new TypeDescription(TypeKind.Enumeration, "/Script/Game.EMood", Values:
        [
            new EnumerationValue("EMood::Happy", 0), new EnumerationValue("EMood::class", 1), new EnumerationValue("EMood::EMood_MAX", -1)
        ]),
        new TypeDescription(TypeKind.Structure, "/Script/Game.Slot", Size: 5, Alignment: 4, Flags: PlainStructure, Properties:
        [
            Property("Index", Int, 0, 4),
            Property("bLocked", new PropertyTypeDescription("BoolProperty"), 4, 1) with { BoolMask = 2 }
        ]),
        new TypeDescription(TypeKind.Structure, "/Script/Game.Item", Size: 32, Alignment: 8, Properties:
        [
            Property("Name", Text, 0, 16),
            Property("Position", Vector, 16, 24)
        ]),
        new TypeDescription(TypeKind.Structure, "/Script/Game.RareItem", "/Script/Game.Item", 40, 8, Properties: [Property("Rarity", Int, 32, 4)]),
        new TypeDescription(TypeKind.Class, "/Script/Engine.Actor", "/Script/CoreUObject.Object", Functions: [new FunctionDescription("Destroy", 0, [])]),
        new TypeDescription(TypeKind.Class, "/Script/Game.Player", "/Script/Engine.Actor",
            Properties:
            [
                Property("Name", Text, 0, 16),
                Property("Player", new PropertyTypeDescription("ObjectProperty", "/Script/Game.Player"), 16, 8),
                Property("bAlive", new PropertyTypeDescription("BoolProperty"), 24, 1),
                Property("My Value_12_0123456789ABCDEF0123456789ABCDEF", Mood, 28, 4),
                Property("Items", new PropertyTypeDescription("ArrayProperty", Element: Item), 32, 16),
                Property("Counts", new PropertyTypeDescription("MapProperty", null, Text, Int), 48, 80),
                Property("Slots", Int, 128, 4) with { Dimension = 3 },
                Property("Unknown", new PropertyTypeDescription("OptionalProperty"), 140, 8)
            ],
            Functions:
            [
                new FunctionDescription("Destroy", 0, []),
                new FunctionDescription("Find", StaticFunction,
                [
                    Property("params", Text, 0, 16) with { Flags = Parameter },
                    Property("Tags", new PropertyTypeDescription("ArrayProperty", Element: Text), 16, 16) with { Flags = Output | 0x2 },
                    Property("OutPosition", Vector, 32, 24) with { Flags = Output },
                    Property("Items", new PropertyTypeDescription("ArrayProperty", Element: Item), 56, 16) with { Flags = Output | 0x8000000 },
                    Property("ReturnValue", new PropertyTypeDescription("ObjectProperty", "/Script/Other.Missing"), 72, 8) with { Flags = Result }
                ])
            ])
    ]);

    [Fact]
    public void GeneratedCodeCompilesAndDescribesTheTypes()
    {
        var assembly = Compile(Dump);
        var player = assembly.GetType("Game.Sdk.Game.Player", true)!;
        var find = player.GetMethod("Find_")!;

        Assert.Equal("Game.Sdk.Engine.Actor", player.BaseType!.FullName);
        Assert.True(find.IsStatic);
        Assert.Equal(typeof(UObject), find.ReturnType);
        Assert.Equal(["params", "tags", "outPosition", "items"], find.GetParameters().Select(parameter => parameter.Name));
        Assert.True(find.GetParameters()[2].IsOut);
        Assert.True(find.GetParameters()[3].ParameterType.IsByRef);
        Assert.NotNull(player.GetProperty("Name_"));
        Assert.NotNull(player.GetProperty("Player_"));
        Assert.NotNull(player.GetProperty("Alive"));
        Assert.Equal("EMood", player.GetProperty("My_Value")!.PropertyType.Name);
        Assert.NotNull(player.GetMethod("GetSlots"));
        Assert.Null(player.GetProperty("Unknown"));
        Assert.Null(player.GetMethod("Destroy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly));
        Assert.Equal("/Script/Game.Player:Destroy", player.GetNestedType("Functions")!.GetField("Destroy")!.GetRawConstantValue());
    }

    [Fact]
    public void PlainStructuresHaveTheNativeLayout()
    {
        var assembly = Compile(Dump);
        var vector = assembly.GetType("Game.Sdk.CoreUObject.Vector", true)!;
        var slot = assembly.GetType("Game.Sdk.Game.Slot", true)!;
        var instance = Activator.CreateInstance(slot)!;

        slot.GetProperty("Locked")!.SetValue(instance, true);

        Assert.Equal(24, System.Runtime.InteropServices.Marshal.SizeOf(vector));
        Assert.Equal(8, System.Runtime.InteropServices.Marshal.SizeOf(slot));
        Assert.Equal((byte)2, slot.GetField("_Locked", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance));
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(assembly.GetType("Game.Sdk.Game.EMood", true)!));
        Assert.Equal("Item", assembly.GetType("Game.Sdk.Game.RareItem", true)!.BaseType!.Name);
    }

    [Fact]
    public void DumpSurvivesARoundTrip()
    {
        var path = Path.GetTempFileName();
        try
        {
            Dump.Write(path);
            Compile(TypeDump.Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Assembly Compile(TypeDump dump)
    {
        var options = new GeneratorOptions("", "", "Game.Sdk", ["/Script/Game"]);
        var sources = new SdkWriter(TypeModel.Create(dump, options), options).GetSources()
            .Select(file => CSharpSyntaxTree.ParseText(file.Source, path: file.Name))
            .ToArray();
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Game.Sdk", sources, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        return Assembly.Load(stream.ToArray());
    }

    private static PropertyDescription Property(string name, PropertyTypeDescription type, int offset, int size) => new(name, type, 0, offset, size, 1);
}
