using System;
using System.Collections.Immutable;
using System.Linq;
using ExcelGen.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

public static class GeneratorTestHelper
{
    public static (Compilation UpdatedCompilation, ImmutableArray<Diagnostic> Diagnostics)
        RunGenerator(string source, IIncrementalGenerator generator)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);

        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelClassAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelColumnAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelGenGenerator).Assembly.Location)
        };

        var compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { syntaxTree },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        // run generator and collect all diagnostics
        var driver = CSharpGeneratorDriver.Create(
            new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                default, 
                trackIncrementalGeneratorSteps: true));

        driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var updatedCompilation,
            out var allDiagnostics);

        return (updatedCompilation, allDiagnostics);
    }
}