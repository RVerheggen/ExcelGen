using System.Runtime.Loader;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

/// <summary>Compiles generated code and runs it, for names and data that are easy to get wrong.</summary>
public sealed class GeneratedExportTests
{
    [Theory]
    [InlineData("public string @class { get; set; } = \"x\";")]
    [InlineData("public char @event { get; set; } = 'x';")]
    [InlineData("public Kind @enum { get; set; }")]
    public void Properties_can_be_named_after_keywords(string property)
    {
        using var file = Export($$"""
            public enum Kind { x }
            [ExcelClass] public class Row { [ExcelColumn] {{property}} }
            """, "new[] { new Row() }.ToExcel()");

        Assert.Equal("x", file.Worksheet(1).Cell(2, 1).GetString());
    }

    [Theory]
    [InlineData("Runtime.Models")]
    [InlineData("T")]
    [InlineData("Demo.ExcelGen")]
    public void Models_can_be_in_any_namespace(string modelNamespace)
    {
        var result = GeneratorTestHarness.Run($$"""
            namespace {{modelNamespace}}
            {
                [global::ExcelGen.Abstractions.ExcelClass]
                public class Row { [global::ExcelGen.Abstractions.ExcelColumn] public int Id { get; set; } }
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Fact]
    public void Lists_of_derived_classes_use_the_closest_model()
    {
        using var file = Export("""
            [ExcelClass] public class Animal { [ExcelColumn] public int Legs { get; set; } = 4; }
            [ExcelClass] public class Dog : Animal { [ExcelColumn] public string Name { get; set; } = "Rex"; }
            public class Puppy : Dog { }
            public class Cat : Animal { }
            """, """
            Create(workbook =>
            {
                workbook.AddSheet("Puppies", new List<Puppy> { new() });
                workbook.AddSheet("Cats", new List<Cat> { new() });
            })
            """);

        Assert.Equal("Rex", file.Worksheet("Puppies").Cell(2, 2).GetString());
        Assert.Equal(4, file.Worksheet("Cats").Cell(2, 1).GetDouble());
        Assert.True(file.Worksheet("Cats").Cell(2, 2).IsEmpty());
    }

    [Fact]
    public void Long_class_names_are_shortened_to_a_valid_sheet_name()
    {
        using var file = Export(
            "[ExcelClass] public class CustomerOrderConfirmationLineItem { [ExcelColumn] public int Id { get; set; } }",
            "new List<CustomerOrderConfirmationLineItem>().ToExcel()");

        Assert.Equal("CustomerOrderConfirmationLineIt", file.Worksheet(1).Name);
    }

    [Fact]
    public void A_null_item_stops_the_export_and_is_named()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Export(
            "[ExcelClass] public class Row { [ExcelColumn] public int Id { get; set; } }",
            "new List<Row> { new(), null! }.ToExcel()"));

        Assert.Contains("Item 2 of the list is null", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Dates_fit_without_any_width_settings()
    {
        using var file = Export("""
            [ExcelClass] public class Row
            {
                [ExcelColumn] public DateTime Date { get; set; }
                [ExcelColumn] public DateTime? Optional { get; set; }
                [ExcelColumn] public int Number { get; set; }
            }
            """, "new List<Row> { new() }.ToExcel()");

        var sheet = file.Worksheet(1);
        Assert.InRange(sheet.Column(1).Width, 15, 20);
        Assert.InRange(sheet.Column(2).Width, 15, 20);
        Assert.InRange(sheet.Column(3).Width, 8, 9.2);
    }

    [Fact]
    public void Generated_code_compiles_with_the_default_language_version_of_dotnet_framework()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            namespace Demo
            {
                public enum Kind { A }
                [ExcelClass] public class Row
                {
                    [ExcelColumn] public string Name { get; set; }
                    [ExcelColumn] public Kind? Kind { get; set; }
                    [ExcelColumn] public char Unsupported { get; set; }
                }
            }
            """, LanguageVersion.CSharp7_3);

        result.Compiles();
    }

    [Fact]
    public void Generated_code_has_no_warnings_about_obsolete_members_or_documentation()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen.Abstractions;
            namespace Demo;
            [Obsolete] [ExcelClass] public class Row
            {
                [Obsolete("old")] [ExcelColumn] public int Id { get; set; }
            }
            """);

        var generated = result.UpdatedCompilation.SyntaxTrees.Skip(1).ToArray();
        Assert.Equal(2, generated.Length);
        var documented = result.UpdatedCompilation.ReplaceSyntaxTree(generated[0], Documented(generated[0]));
        documented = documented.ReplaceSyntaxTree(generated[1], Documented(generated[1]));
        Assert.DoesNotContain(
            documented.GetDiagnostics(TestContext.Current.CancellationToken),
            static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning);

        // Missing comments are only reported when the compiler creates a documentation file.
        static SyntaxTree Documented(SyntaxTree tree) =>
            tree.WithRootAndOptions(tree.GetRoot(), ((CSharpParseOptions)tree.Options).WithDocumentationMode(DocumentationMode.Diagnose));
    }

    private static ClosedXML.Excel.XLWorkbook Export(string models, string workbook)
    {
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.Collections.Generic;
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
            namespace Demo;
            {{models}}
            public static class Program
            {
                public static ExcelWorkbook Run() => {{workbook}};

                private static ExcelWorkbook Create(Action<ExcelWorkbook> addSheets)
                {
                    var workbook = WorkbookFactory.Create();
                    addSheets(workbook);
                    return workbook;
                }
            }
            """);
        result.Compiles();

        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly).Success);
        assembly.Position = 0;
        var run = new AssemblyLoadContext("Export", isCollectible: true)
            .LoadFromStream(assembly)
            .GetType("Demo.Program")!
            .GetMethod("Run")!
            .CreateDelegate<Func<ExcelWorkbook>>();
        return ExcelFile.Open(run());
    }
}
