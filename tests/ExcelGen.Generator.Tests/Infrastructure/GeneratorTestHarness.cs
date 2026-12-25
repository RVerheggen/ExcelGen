using System.Collections.Immutable;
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
        params MetadataReference[] additionalReferences) =>
        Run(source, LanguageVersion.Preview, assemblyName, additionalReferences);

    public static GeneratorTestContext Run(
        string source,
        LanguageVersion languageVersion,
        string assemblyName = "ExcelGen.Generator.Tests.Input",
        params MetadataReference[] additionalReferences)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(languageVersion);
        var compilation = CSharpCompilation.Create(
            assemblyName: assemblyName,
            syntaxTrees: [CSharpSyntaxTree.ParseText(source, parseOptions)],
            references: References.AddRange(additionalReferences),
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: languageVersion >= LanguageVersion.CSharp8
                    ? NullableContextOptions.Enable
                    : NullableContextOptions.Disable));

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

    /// <summary>
    /// Runs the generator, applies an edit, and returns the result of the second, incremental run.
    /// </summary>
    public static GeneratorRunResult RunAfterEdit(string[] sources, int editedSource, string newSource)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions)).ToArray();
        var compilation = CSharpCompilation.Create(
            "ExcelGen.Generator.Tests.Input",
            trees,
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new ExcelGenGenerator().AsSourceGenerator()],
            parseOptions: parseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGenerators(compilation);
        var edited = compilation.ReplaceSyntaxTree(
            trees[editedSource],
            CSharpSyntaxTree.ParseText(newSource, parseOptions));
        return driver.RunGenerators(edited).GetRunResult().Results.Single();
    }

    private static ImmutableArray<MetadataReference> CreateReferences()
    {
        var assemblyPaths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
            .Split(Path.PathSeparator);

        return assemblyPaths
            .Append(typeof(ExcelClassAttribute).Assembly.Location)
            .Append(typeof(ExcelWorkbook).Assembly.Location)
            .Append(typeof(WorkbookFactory).Assembly.Location)
            .Append(typeof(ExcelGenGenerator).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    }
}
