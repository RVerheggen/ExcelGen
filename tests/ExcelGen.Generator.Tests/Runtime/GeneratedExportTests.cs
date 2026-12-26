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

    [Theory]
    [InlineData("")]
    [InlineData("?")]
    public void Dates_and_times_become_real_dates_and_times_in_Excel(string nullable)
    {
        using var file = Export($$"""
            [ExcelClass] public class Row
            {
                [ExcelColumn] public DateOnly{{nullable}} Date { get; set; } = new DateOnly(2024, 12, 24);
                [ExcelColumn] public TimeOnly{{nullable}} Time { get; set; } = new TimeOnly(13, 30, 15);
                [ExcelColumn] public DateTimeOffset{{nullable}} Moment { get; set; } = new DateTimeOffset(2024, 12, 24, 14, 0, 0, TimeSpan.FromHours(2));
                [ExcelColumn(Format = "HH:mm")] public TimeOnly{{nullable}} Short { get; set; } = new TimeOnly(9, 5);
            }
            """, "new[] { new Row() }.ToExcel()");

        var row = file.Worksheet(1).Row(2);
        Assert.Equal(new DateTime(2024, 12, 24), row.Cell(1).GetDateTime());
        Assert.Equal(14, row.Cell(1).Style.NumberFormat.NumberFormatId);
        Assert.Equal((13.5 + 15 / 3600d) / 24, row.Cell(2).Value.GetUnifiedNumber(), 12);
        Assert.Equal(21, row.Cell(2).Style.NumberFormat.NumberFormatId);
        // Excel has no offsets: the date and time are the ones the value shows.
        Assert.Equal(new DateTime(2024, 12, 24, 14, 0, 0), row.Cell(3).GetDateTime());
        Assert.Equal("HH:mm", row.Cell(4).Style.NumberFormat.Format);
    }

    [Fact]
    public void Uri_properties_become_links_with_the_style_of_their_column()
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true, FontName = "Arial", FontSize = 12)] public class Row
            {
                [ExcelColumn(HorizontalAlignment = ExcelHorizontalAlignment.Right)] public Uri Site { get; set; } = new Uri("https://example.com/a-long-address");
                [ExcelColumn] public Uri? Empty { get; set; }
                [ExcelColumn] public string Text { get; set; } = "https://example.com/a-long-address";
            }
            """, "new[] { new Row() }.ToExcel()");

        var sheet = file.Worksheet(1);
        var cell = sheet.Cell(2, 1);
        Assert.Equal("HYPERLINK(\"https://example.com/a-long-address\")", cell.FormulaA1);
        Assert.Equal("Arial", cell.Style.Font.FontName);
        Assert.Equal(12, cell.Style.Font.FontSize);
        Assert.Equal(ClosedXML.Excel.XLAlignmentHorizontalValues.Right, cell.Style.Alignment.Horizontal);
        Assert.Equal(sheet.Column(3).Width, sheet.Column(1).Width);
        Assert.True(sheet.Cell(2, 2).IsEmpty());
    }

    [Fact]
    public void Links_can_be_turned_off_for_a_column()
    {
        using var file = Export("""
            [ExcelClass] public class Row
            {
                [ExcelColumn(IsLink = false)] public Uri Site { get; set; } = new Uri("https://example.com/Café");
                [ExcelColumn(IsLink = false)] public Uri? Empty { get; set; }
                [ExcelColumn(IsLink = true)] public Uri Link { get; set; } = new Uri("https://example.com");
            }
            """, "new[] { new Row() }.ToExcel()");

        var row = file.Worksheet(1).Row(2);
        Assert.False(row.Cell(1).HasFormula);
        Assert.Equal("https://example.com/Café", row.Cell(1).GetString());
        Assert.Equal(ClosedXML.Excel.XLFontUnderlineValues.None, row.Cell(1).Style.Font.Underline);
        Assert.True(row.Cell(2).IsEmpty());
        Assert.True(row.Cell(3).HasFormula);
    }

    [Fact]
    public void Booleans_can_be_shown_as_numbers_texts_and_checkboxes()
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true)] public class Row
            {
                [ExcelColumn(BooleanStyle = BooleanStyle.Number)] public bool Number { get; set; }
                [ExcelColumn(BooleanStyle = BooleanStyle.Number, Format = "0.0")] public bool? OptionalNumber { get; set; }
                [ExcelColumn(TrueText = "Yes \"!\"", FalseText = "No")] public bool Text { get; set; }
                [ExcelColumn(TrueText = "Yes", FalseText = "")] public bool? OptionalText { get; set; }
                [ExcelColumn(BooleanStyle = BooleanStyle.Checkbox)] public bool Checkbox { get; set; }
                [ExcelColumn(BooleanStyle = BooleanStyle.Checkbox)] public bool? OptionalCheckbox { get; set; }
                [ExcelColumn(BooleanStyle = BooleanStyle.TrueFalse)] public bool Normal { get; set; }
            }
            """, """
            new[]
            {
                new Row { Number = true, OptionalNumber = true, Text = true, OptionalText = true, Checkbox = true, OptionalCheckbox = true, Normal = true },
                new Row { OptionalNumber = false, OptionalText = false, OptionalCheckbox = false },
                new Row()
            }.ToExcel()
            """);

        var sheet = file.Worksheet(1);
        Assert.Equal([1, 1, "Yes \"!\"", "Yes", true, true, true], Values(2));
        Assert.Equal([0, 0, "No", ClosedXML.Excel.Blank.Value, false, false, false], Values(3));
        Assert.Equal([0, ClosedXML.Excel.Blank.Value, "No", ClosedXML.Excel.Blank.Value, false, ClosedXML.Excel.Blank.Value, false], Values(4));
        Assert.Equal("0.0", sheet.Cell(2, 2).Style.NumberFormat.Format);

        ClosedXML.Excel.XLCellValue[] Values(int row) =>
            [.. Enumerable.Range(1, 7).Select(column => sheet.Cell(row, column).Value)];
    }

    [Fact]
    public void Missing_dates_and_times_give_empty_cells()
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true)] public class Row
            {
                [ExcelColumn] public DateOnly? Date { get; set; }
                [ExcelColumn] public TimeOnly? Time { get; set; }
                [ExcelColumn] public DateTimeOffset? Moment { get; set; }
            }
            """, "new[] { new Row() }.ToExcel()");

        Assert.All(Enumerable.Range(1, 3), column => Assert.True(file.Worksheet(1).Cell(2, column).IsEmpty()));
    }

    [Theory]
    [InlineData("false")]
    [InlineData("true")]
    public void Columns_are_as_wide_as_their_kind_of_date_needs(string autoSize)
    {
        using var file = Export($$"""
            [ExcelClass(AutoSizeColumns = {{autoSize}}, FontSize = 20)] public class Row
            {
                [ExcelColumn(ColumnName = "a")] public TimeOnly Time { get; set; } = new TimeOnly(23, 59, 59);
                [ExcelColumn(ColumnName = "b")] public DateOnly Date { get; set; } = new DateOnly(2024, 12, 24);
                [ExcelColumn(ColumnName = "c")] public DateTimeOffset Moment { get; set; } = new DateTimeOffset(2024, 12, 24, 13, 30, 0, TimeSpan.Zero);
            }
            """, "new[] { new Row() }.ToExcel()");

        var sheet = file.Worksheet(1);
        Assert.True(sheet.Column(1).Width > 10);
        Assert.True(sheet.Column(2).Width > sheet.Column(1).Width);
        Assert.True(sheet.Column(3).Width > sheet.Column(2).Width);
    }

    [Theory]
    [InlineData("new List<Row> { new(), new(), new() }", 4)]
    [InlineData("new List<Row>()", 1)]
    [InlineData("Enumerable.Repeat(new Row(), 2).Select(row => row)", 3)]
    public void The_header_can_stay_visible_and_get_filter_buttons(string items, int lastRow)
    {
        using var file = Export("""
            [ExcelClass(FreezeHeader = true, AutoFilter = true, AutoSizeColumns = true, AllowOrderGaps = true)] public class Row
            {
                [ExcelColumn(Order = 2)] public int Id { get; set; }
                [ExcelColumn(Order = 4)] public string Name { get; set; } = "x";
            }
            """, items + ".ToExcel()");

        var sheet = file.Worksheet(1);
        Assert.Equal(1, sheet.SheetView.SplitRow);
        Assert.Equal(0, sheet.SheetView.SplitColumn);
        Assert.Equal($"B1:D{lastRow}", sheet.AutoFilter.Range.RangeAddress.ToString());
    }

    [Fact]
    public void Headers_are_not_frozen_or_filtered_by_default()
    {
        using var file = Export(
            "[ExcelClass] public class Row { [ExcelColumn] public int Id { get; set; } }",
            "new[] { new Row() }.ToExcel()");

        Assert.Equal(0, file.Worksheet(1).SheetView.SplitRow);
        Assert.False(file.Worksheet(1).AutoFilter.IsEnabled);
    }

    [Fact]
    public void Automatic_sizing_leaves_room_for_filter_buttons_in_the_header_only()
    {
        const string Properties = """
            [ExcelColumn(ColumnName = "Long header")] public int Header { get; set; }
            [ExcelColumn(ColumnName = "Long header ", HorizontalAlignment = ExcelHorizontalAlignment.Center)] public int Centered { get; set; }
            [ExcelColumn(ColumnName = "a")] public string Data { get; set; } = "A much longer value";
            """;
        using var file = Export($$"""
            [ExcelClass(AutoSizeColumns = true)] public class Plain { {{Properties}} }
            [ExcelClass(AutoSizeColumns = true, AutoFilter = true)] public class Filtered { {{Properties}} }
            """, """
            Create(workbook =>
            {
                workbook.AddSheet("Plain", new[] { new Plain() });
                workbook.AddSheet("Filtered", new[] { new Filtered() });
            })
            """);

        double Extra(int column) => file.Worksheet("Filtered").Column(column).Width - file.Worksheet("Plain").Column(column).Width;
        Assert.InRange(Extra(1), 2, 3.5);
        Assert.InRange(Extra(2), 4.5, 6);
        Assert.Equal(0, Extra(3), 3);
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
            using System.Linq;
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
