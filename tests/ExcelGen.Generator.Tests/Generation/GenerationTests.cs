namespace ExcelGen.Generator.Tests;

public class GenerationTests
{
    [Fact]
    public void Does_not_generate_code_for_a_type_without_excel_class_attribute()
    {
        var result = GeneratorTestHarness.Run("""
            namespace Demo;
            public class Person { public string Name { get; set; } = ""; }
            """);

        Assert.Empty(result.RunResult.Results.Single().GeneratedSources);
        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Fact]
    public void Generates_compilable_mapper_and_dispatcher_for_a_valid_model()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            namespace Demo;
            [ExcelClass]
            public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
                [ExcelColumn(Format = "yyyy-MM-dd")] public DateTime BirthDate { get; set; }
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(2, result.RunResult.Results.Single().GeneratedSources.Length);
        result.EmitsSource("Person_ExcelMapper.g.cs");
        result.EmitsSource("ExcelGen_Dispatcher.g.cs");
    }

    [Fact]
    public void Generates_headers_values_and_formats_for_annotated_properties()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            namespace Demo;
            [ExcelClass]
            public class Person
            {
                [ExcelColumn(Name = "Full Name")] public string Name { get; set; } = "";
                [ExcelColumn(Format = "dd-MM-yyyy")] public DateTime BirthDate { get; set; }
                public string NotExported { get; set; } = "";
            }
            """);

        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        Assert.Contains("SetHeaderCell(ws, 1, 1, @\"Full Name\")", source, StringComparison.Ordinal);
        Assert.Contains("SetHeaderCell(ws, 1, 2, @\"BirthDate\")", source, StringComparison.Ordinal);
        Assert.Contains("SetCellValue(ws, rowIndex, 1, item.Name)", source, StringComparison.Ordinal);
        Assert.Contains("SetCellValue(ws, rowIndex, 2, item.BirthDate)", source, StringComparison.Ordinal);
        Assert.Contains("SetColumnNumberFormat(ws, 2, @\"dd-MM-yyyy\")", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NotExported", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Places_explicit_columns_before_implicit_columns()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass]
            public class Person
            {
                [ExcelColumn(Order = 1)] public string First { get; set; } = "";
                [ExcelColumn] public string Middle { get; set; } = "";
                [ExcelColumn(Order = 2)] public string Last { get; set; } = "";
            }
            """);

        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        var first = source.IndexOf("item.First", StringComparison.Ordinal);
        var last = source.IndexOf("item.Last", StringComparison.Ordinal);
        var middle = source.IndexOf("item.Middle", StringComparison.Ordinal);

        Assert.True(first < last && last < middle, source);
    }

    [Fact]
    public void Generates_class_and_column_formatting_calls()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass(AutoSizeColumns = true, FontName = "Arial", FontSize = 12, HeaderBackgroundColor = "#0A141E")]
            public class Person
            {
                [ExcelColumn(Width = 25.5)] public string Name { get; set; } = "";
            }
            """);

        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        Assert.Contains("SetDefaultFont(ws, @\"Arial\", 12)", source, StringComparison.Ordinal);
        Assert.Contains("SetHeaderBackgroundColor(ws, 10, 20, 30, 1)", source, StringComparison.Ordinal);
        Assert.Contains("EnableColumnAutoSize(ws)", source, StringComparison.Ordinal);
        Assert.Contains("SetColumnWidth(ws, 1, 25.5", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Unsupported_types_are_written_through_the_object_overload()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Person
            {
                [ExcelColumn] public System.IntPtr Initial { get; set; }
                [ExcelColumn] public object? Total { get; set; }
            }
            """);

        result.Compiles();
        var source = result.GeneratedSource("Person_ExcelMapper.g.cs").Replace(" ", "", StringComparison.Ordinal);
        Assert.Contains("SetCellValue(ws,rowIndex,1,(object?)item.Initial)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Generates_the_runtime_extension_and_convenience_api()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            """);

        var source = result.GeneratedSource("ExcelGen_Dispatcher.g.cs");
        Assert.Contains("public static void AddSheet<T>", source, StringComparison.Ordinal);
        Assert.Contains("public static ExcelWorkbook ToExcel", source, StringComparison.Ordinal);
        Assert.Contains("sheetName ?? \"Person\"", source, StringComparison.Ordinal);
        Assert.Contains("Person_ExcelMapper.AddSheet", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_files_and_classes_are_marked_as_generated()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            """);

        result.Compiles();
        foreach (var source in result.RunResult.Results.Single().GeneratedSources)
        {
            Assert.StartsWith("// <auto-generated />", source.SourceText.ToString(), StringComparison.Ordinal);
            var classes = source.SyntaxTree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
                .ToArray();
            Assert.NotEmpty(classes);

            // A partial class can only have the attribute on one of its parts.
            Assert.All(classes.GroupBy(static declaration => declaration.Identifier.Text), static parts => Assert.Matches(
                """GeneratedCode\("ExcelGen", "\d+\.\d+\.\d+[^"+]*"\)""",
                string.Concat(parts.Select(static declaration => declaration.AttributeLists.ToString()))));
        }
    }
}
