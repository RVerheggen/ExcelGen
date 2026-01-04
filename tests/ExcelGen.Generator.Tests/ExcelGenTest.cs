using System;
using System.Linq;
using ExcelGen.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

public static class ExcelGenTest
{
    public static GeneratorDriverRunResult Run(string source, IIncrementalGenerator generator)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);

        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelGenGenerator).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelClassAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ExcelColumnAttribute).Assembly.Location)
        };

        var compilation = CSharpCompilation.Create(
            "Tests",
            syntaxTrees: [syntaxTree],
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        // Wrap incremental generator into ISourceGenerator
        var sourceGen = generator.AsSourceGenerator();

        var driver = CSharpGeneratorDriver.Create(generators: [sourceGen], driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps:true));

        // Run generators
        GeneratorDriver runDriver = driver.RunGenerators(compilation);

        // Get the run result
        var result = runDriver.GetRunResult();

        return result;
    }
}