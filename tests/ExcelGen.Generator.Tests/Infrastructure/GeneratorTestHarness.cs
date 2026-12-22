using System.Collections.Immutable;
using ClosedXML.Excel;
using ExcelGen.Abstractions;
using ExcelGen.Generator;
using ExcelGen.Runtime;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

internal static class GeneratorTestHarness
{
    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static GeneratorTestContext Run(
        string source,
        string assemblyName = "ExcelGen.Generator.Tests.Input",
        params MetadataReference[] additionalReferences)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create(
            assemblyName: assemblyName,
            syntaxTrees: [CSharpSyntaxTree.ParseText(source, parseOptions)],
            references: References.AddRange(additionalReferences),
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new ExcelGenGenerator().AsSourceGenerator()],
            parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var updatedCompilation,
            out var driverDiagnostics);

        return new GeneratorTestContext(
            compilation,
            updatedCompilation,
            driver.GetRunResult(),
            driverDiagnostics);
    }

    private static ImmutableArray<MetadataReference> CreateReferences()
    {
        var assemblyPaths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
            .Split(Path.PathSeparator);

        return assemblyPaths
            .Append(typeof(ExcelClassAttribute).Assembly.Location)
            .Append(typeof(ExcelWorkbook).Assembly.Location)
            .Append(typeof(XLWorkbook).Assembly.Location)
            .Append(typeof(ExcelGenGenerator).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    }
}
