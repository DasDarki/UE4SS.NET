using UE4SS.Generator;
using UE4SS.Reflection;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: UE4SS.NET.Generator <configuration.json>");
    return 1;
}

var options = GeneratorOptions.Read(args[0]);
var model = TypeModel.Create(TypeDump.Read(options.Dump), options);
var fileCount = new SdkWriter(model, options).Write();
Console.WriteLine($"{model.Types.Count} types written to {fileCount} files in {options.Output}");
return 0;
