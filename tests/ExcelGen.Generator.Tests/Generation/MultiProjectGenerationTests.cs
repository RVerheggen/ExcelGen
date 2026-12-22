namespace ExcelGen.Generator.Tests;

public class MultiProjectGenerationTests
{
    private const string LibrarySource = """
        using ExcelGen.Abstractions;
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
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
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
    public void Project_without_models_can_export_referenced_models()
    {
        var library = GeneratorTestHarness.Run(LibrarySource, "Lib");
        var app = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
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
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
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
}
