using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.Generator.Tests;

public class MultiProjectGenerationTests
{
    private const string LibrarySource = """
        using ExcelGen;
        namespace Lib;
        [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
        """;

    [Theory]
    [InlineData("")]
    [InlineData("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"App\")]")]
    public void Project_with_models_can_export_its_own_and_referenced_models(string assemblyAttribute)
    {
        var library = GeneratorTestHarness.Run(
            LibrarySource.Replace("namespace Lib;", assemblyAttribute + " namespace Lib;", StringComparison.Ordinal),
            "Lib");

        // Both projects deliberately define a model called Person.
        var app = GeneratorTestHarness.Run("""
            using System.Collections.Generic;
            using ExcelGen;
            namespace App;
            [ExcelClass] public class Person { [ExcelColumn] public int Id { get; set; } }
            public static class Export
            {
                public static void Run(List<Person> own, List<Lib.Person> referenced)
                {
                    var workbook = own.ToExcel();
                    workbook.AddSheet("Own", own);
                    workbook.AddSheet("Referenced", referenced);
                    referenced.ToExcel();
                }
            }
            """, "App", library.ToReference());

        app.HasNoGeneratorDiagnostics();
        app.Compiles();
    }

    [Fact]
    public void Defaults_only_apply_to_the_project_that_sets_them()
    {
        var library = GeneratorTestHarness.Run(
            LibrarySource.Replace("namespace Lib;", "[assembly: ExcelDefaults(AutoSizeColumns = true)] namespace Lib;", StringComparison.Ordinal),
            "Lib");
        var app = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass] public class Row : Lib.Person { [ExcelColumn] public int Id { get; set; } }
            """, "App", library.ToReference());

        Assert.Contains("EnableColumnAutoSize", library.GeneratedSource("Person_ExcelMapper.g.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("EnableColumnAutoSize", app.GeneratedSource("Row_ExcelMapper.g.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Project_without_models_can_export_referenced_models()
    {
        var library = GeneratorTestHarness.Run(LibrarySource, "Lib");
        var app = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace App;
            public static class Export
            {
                public static void Run(ExcelWorkbook workbook, Lib.Person[] people) =>
                    workbook.AddSheet("People", people);
            }
            """, "App", library.ToReference());

        app.Compiles();
    }

    [Fact]
    public void Generic_code_can_still_add_sheets_within_a_project()
    {
        var result = GeneratorTestHarness.Run("""
            using System.Collections.Generic;
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            public static class Export
            {
                public static void Run<T>(ExcelWorkbook workbook, IEnumerable<T> items) =>
                    workbook.AddSheet("Items", items);
            }
            """);

        result.Compiles();
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp7_3)]
    [InlineData(LanguageVersion.Preview)]
    public void Generic_methods_use_the_projects_own_AddSheet_when_internals_are_shared(
        LanguageVersion languageVersion)
    {
        var library = GeneratorTestHarness.Run(
            LibrarySource.Replace(
                "namespace Lib;",
                "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"App\")] namespace Lib;",
                StringComparison.Ordinal),
            "Lib");

        var app = GeneratorTestHarness.Run("""
            using System.Collections.Generic;
            using ExcelGen;
            namespace App
            {
                [ExcelClass] public class Book { [ExcelColumn] public int Id { get; set; } }
                public static class Export
                {
                    public static void Run<T>(ExcelWorkbook workbook, List<T> items) => workbook.AddSheet("Items", items);
                }
            }
            """, languageVersion, "App", library.ToReference());

        app.Compiles();
        var call = app.OriginalCompilation.SyntaxTrees.Single().GetRoot(TestContext.Current.CancellationToken).DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single();
        var model = app.UpdatedCompilation.GetSemanticModel(call.SyntaxTree);
        Assert.Equal("App", model.GetSymbolInfo(call, TestContext.Current.CancellationToken).Symbol!.ContainingAssembly.Name);
    }
}
