using System.Collections.Immutable;
using ClosedXML.Excel;
using ExcelGen.Abstractions;
using ExcelGen.Generator;
using ExcelGen.Runtime;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

internal sealed record GeneratorTestContext(
    Compilation OriginalCompilation,
    Compilation UpdatedCompilation,
    GeneratorDriverRunResult RunResult,
    ImmutableArray<Diagnostic> DriverDiagnostics)
{
    public ImmutableArray<Diagnostic> GeneratorDiagnostics => RunResult.Diagnostics;

    public ImmutableArray<Diagnostic> CompilationErrors => UpdatedCompilation
        .GetDiagnostics()
        .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToImmutableArray();

    public string GeneratedSource(string hintName) => RunResult.Results
        .SelectMany(static result => result.GeneratedSources)
        .Single(source => source.HintName == hintName)
        .SourceText
        .ToString();
}

internal static class GeneratorTestHarness
{
    private static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static GeneratorTestContext Run(string source)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName: "ExcelGen.Generator.Tests.Input",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview))],
            references: References,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new ExcelGenGenerator().AsSourceGenerator()],
            parseOptions: CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview));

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
