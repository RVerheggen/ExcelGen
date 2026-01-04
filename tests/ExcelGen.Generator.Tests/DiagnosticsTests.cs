using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerifyXunit;
using Xunit;

namespace ExcelGen.Generator.Tests;

public class DiagnosticsTests
{
    [Fact]
    public Task Reports_negative_order_diagnostic()
    {
        var source = """
                     using ExcelGen.Abstractions;

                     [ExcelClass]
                     public class Person
                     {
                         [ExcelColumn(Order = -1)]
                         public string Name { get; set; }
                     }
                     """;

        // use all loaded assemblies as references
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .ToList();
        
        var compilation = CSharpCompilation.Create(
            "Tests",
            new[] { CSharpSyntaxTree.ParseText(source) },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var driver = CSharpGeneratorDriver.Create(new ExcelGenGenerator().AsSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var updatedCompilation,
            out var diagnostics
        );

        // Snapshot the run result including diagnostics + generated sources
        return Verifier.Verify(new { Diagnostics = diagnostics, GeneratedTrees = updatedCompilation.SyntaxTrees });
    }
}