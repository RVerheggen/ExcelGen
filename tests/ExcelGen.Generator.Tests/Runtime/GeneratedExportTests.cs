using System.Runtime.Loader;
using ExcelGen;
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
                [global::ExcelGen.ExcelClass]
                public class Row { [global::ExcelGen.ExcelColumn] public int Id { get; set; } }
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
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Number)] public bool Number { get; set; }
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Number, Format = "0.0")] public bool? OptionalNumber { get; set; }
                [ExcelColumn(TrueText = "Yes \"!\"", FalseText = "No")] public bool Text { get; set; }
                [ExcelColumn(TrueText = "Yes", FalseText = "")] public bool? OptionalText { get; set; }
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool Checkbox { get; set; }
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool? OptionalCheckbox { get; set; }
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.TrueFalse)] public bool Normal { get; set; }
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

    [Theory]
    [InlineData("new List<Row> { new Row { Id = 1, Site = new Uri(\"https://example.com\") }, new Row(), new Row { Id = 3, Notes = \"x\" } }")]
    [InlineData("new[] { 1, 0, 3 }.Select(i => i == 1 ? new Row { Id = 1, Site = new Uri(\"https://example.com\") } : i == 0 ? new Row() : new Row { Id = 3, Notes = \"x\" })")]
    public void Colors_apply_to_the_header_and_to_every_cell_up_to_the_last_row(string items)
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true, HeaderBackgroundColor = "#1F4E79", HeaderTextColor = ExcelColors.White)] public class Row
            {
                [ExcelColumn] public int? Id { get; set; }
                [ExcelColumn(TextColor = "#C00000")] public Uri? Site { get; set; }
                [ExcelColumn(BackgroundColor = "#FFF2CC")] public string? Notes { get; set; }
                [ExcelColumn(TextColor = "#C00000", BackgroundColor = "#E2EFDA")] public DateTime? Date { get; set; }
                [ExcelColumn] public string? Plain { get; set; }
            }
            """, $"({items}).ToExcel()");

        var sheet = file.Worksheet(1);
        for (var column = 1; column <= 5; column++)
        {
            Assert.Equal("FF1F4E79", Fill(1, column));
            Assert.Equal("FFFFFFFF", TextColor(1, column));
        }

        for (var row = 2; row <= 4; row++)
        {
            Assert.Equal("FFFFF2CC", Fill(row, 3));
            Assert.Equal("FFE2EFDA", Fill(row, 4));
            Assert.Equal("FFC00000", TextColor(row, 4));
        }

        Assert.Equal("FFC00000", TextColor(2, 2));
        Assert.Equal(1, sheet.Cell(2, 1).Value);
        Assert.Equal(3, sheet.Cell(4, 1).Value);
        Assert.Equal("x", sheet.Cell(4, 3).Value);
        foreach (var cell in new[] { sheet.Cell(2, 1), sheet.Cell(2, 5), sheet.Cell(5, 3), sheet.Cell(5, 4) })
            Assert.Equal(ClosedXML.Excel.XLFillPatternValues.None, cell.Style.Fill.PatternType);

        string Fill(int row, int column) => Hex(sheet.Cell(row, column).Style.Fill.BackgroundColor);
        string TextColor(int row, int column) => Hex(sheet.Cell(row, column).Style.Font.FontColor);
        static string Hex(ClosedXML.Excel.XLColor color) => color.Color.ToArgb().ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData("")]
    [InlineData(".Select(row => row)")]
    public void Conditional_styles_apply_to_cells_and_rows(string query)
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true, FontName = "Arial")]
            [ExcelStyleWhen(nameof(Row.IsCancelled), TextColor = "#808080", BackgroundColor = "#EEEEEE")]
            [ExcelStyleWhen(nameof(Row.IsNew), Bold = true)]
            public class Row
            {
                [ExcelColumn, ExcelStyleWhen(nameof(IsLate), TextColor = "#C00000", Bold = true), ExcelStyleWhen(nameof(IsPaid), BackgroundColor = "#E2EFDA")] public DateTime? Due { get; set; }
                [ExcelColumn(BackgroundColor = "#FFF2CC", Format = "0.0")] public int? Amount { get; set; }
                [ExcelColumn] public Uri? Site { get; set; }
                [ExcelColumn] public string? Text { get; set; }
                public bool IsLate { get; set; }
                public bool IsPaid { get; set; }
                public bool IsCancelled { get; set; }
                public bool IsNew { get; set; }
            }
            """, $$"""
            new[]
            {
                new Row { Due = new DateTime(2026, 1, 2), Amount = 1, Site = new Uri("https://example.com"), Text = "a" },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 2, Site = new Uri("https://example.com"), Text = "b", IsLate = true, IsCancelled = true, IsNew = true },
                new Row { IsCancelled = true },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 4, Text = "d", IsNew = true },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 5, Text = "e" },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 6, Text = "f", IsPaid = true, IsNew = true },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 7, Text = "g", IsPaid = true, IsCancelled = true },
                new Row { Due = new DateTime(2026, 1, 2), Amount = 8, Text = "h", IsPaid = true, IsLate = true }
            }{{query}}.ToExcel()
            """);

        const string None = "none";
        var sheet = file.Worksheet(1);
        Assert.Equal(["FF000000", "FF000000", "FF0563C1", "FF000000"], Cells(2, TextColor));
        Assert.Equal([None, "FFFFF2CC", None, None], Cells(2, Fill));
        Assert.Equal(["FFC00000", "FF808080", "FF808080", "FF808080"], Cells(3, TextColor));
        Assert.Equal(["FFEEEEEE", "FFEEEEEE", "FFEEEEEE", "FFEEEEEE"], Cells(3, Fill));
        Assert.Equal([true, false, false, false], Cells(3, IsBold));
        Assert.Equal(["FFEEEEEE", "FFEEEEEE", "FFEEEEEE", "FFEEEEEE"], Cells(4, Fill));
        Assert.Equal([None, "FFFFF2CC", None, None], Cells(5, Fill));
        Assert.Equal([true, true, true, true], Cells(5, IsBold));
        Assert.Equal(Cells(2, Fill), Cells(6, Fill));
        Assert.Equal([false, false, false, false], Cells(6, IsBold));
        Assert.Equal(["FFE2EFDA", "FFFFF2CC", None, None], Cells(7, Fill));
        Assert.Equal([true, true, true, true], Cells(7, IsBold));
        Assert.Equal(["FFE2EFDA", "FFEEEEEE", "FFEEEEEE", "FFEEEEEE"], Cells(8, Fill));
        Assert.Equal("FF808080", TextColor(sheet.Cell(8, 1)));
        Assert.Equal([None, "FFFFF2CC", None, None], Cells(9, Fill));
        Assert.Equal("FFC00000", TextColor(sheet.Cell(9, 1)));

        Assert.All(Enumerable.Range(2, 5), row => Assert.Equal("Arial", sheet.Cell(row, 4).Style.Font.FontName));
        Assert.Equal("0.0", sheet.Cell(3, 2).Style.NumberFormat.Format);
        Assert.Equal(new DateTime(2026, 1, 2), sheet.Cell(3, 1).Value);
        Assert.True(sheet.Cell(3, 3).HasFormula);
        Assert.True(sheet.Column(3).Width > 15);

        T[] Cells<T>(int row, Func<ClosedXML.Excel.IXLCell, T> read) => [.. Enumerable.Range(1, 4).Select(column => read(sheet.Cell(row, column)))];
        static bool IsBold(ClosedXML.Excel.IXLCell cell) => cell.Style.Font.Bold;
        static string TextColor(ClosedXML.Excel.IXLCell cell) => Hex(cell.Style.Font.FontColor);
        static string Fill(ClosedXML.Excel.IXLCell cell) =>
            cell.Style.Fill.PatternType == ClosedXML.Excel.XLFillPatternValues.None ? None : Hex(cell.Style.Fill.BackgroundColor);
        static string Hex(ClosedXML.Excel.XLColor color) => color.Color.ToArgb().ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void Automatic_width_leaves_room_for_bold_cells()
    {
        const string Models = """
            [ExcelClass(AutoSizeColumns = true)] public class Row
            {
                [ExcelColumn(Name = "A")] public string Normal { get; set; } = "A long text that decides the width";
                [ExcelColumn(Name = "B"), ExcelStyleWhen(nameof(IsBold), Bold = true)] public string Bold { get; set; } = "A long text that decides the width";
                public bool IsBold { get; set; }
            }
            """;
        using var file = Export(Models, "new[] { new Row { IsBold = true }, new Row() }.ToExcel()");

        Assert.True(file.Worksheet(1).Column(2).Width > file.Worksheet(1).Column(1).Width);
    }

    [Theory]
    [InlineData("")]
    [InlineData(".Select(row => row)")]
    public void Totals_are_calculated_below_the_data(string query)
    {
        using var file = Export("""
            [ExcelClass(AutoFilter = true, AutoSizeColumns = true)]
            public class Row
            {
                [ExcelColumn(BackgroundColor = "#FFF2CC")] public string Name { get; set; } = "x";
                [ExcelColumn(Format = "0.00", Total = ExcelTotal.Sum, BackgroundColor = "#FFF2CC"), ExcelStyleWhen(nameof(IsRed), TextColor = "#FF0000")] public decimal Amount { get; set; }
                [ExcelColumn(Total = ExcelTotal.Average)] public int? Rating { get; set; }
                [ExcelColumn(Total = ExcelTotal.Count, Format = "yyyy")] public DateTime? Paid { get; set; }
                [ExcelColumn(Total = ExcelTotal.Min)] public DateTime First { get; set; }
                [ExcelColumn(Total = ExcelTotal.Max)] public DateTime Last { get; set; }
                [ExcelColumn(Total = ExcelTotal.Sum)] public TimeSpan Worked { get; set; }
                [ExcelColumn(Total = ExcelTotal.Sum, BooleanStyle = ExcelBooleanStyle.Number)] public bool IsRed { get; set; }
                [ExcelColumn(Total = ExcelTotal.Count)] public Uri? Site { get; set; }
                [ExcelColumn(Total = ExcelTotal.Average)] public double? Nothing { get; set; }
                [ExcelColumn] public string Notes { get; set; } = "y";
            }
            """, $$"""
            new[]
            {
                new Row { Amount = 0.1m, Rating = 4, Paid = new DateTime(2026, 1, 1), First = new DateTime(2026, 1, 2), Last = new DateTime(2026, 1, 2), Worked = TimeSpan.FromHours(20) },
                new Row { Amount = 0.2m, First = new DateTime(2025, 1, 2), Last = new DateTime(2026, 1, 2, 12, 0, 0), Worked = TimeSpan.FromHours(10), Site = new Uri("https://example.com") },
                new Row { Amount = -2, Rating = 5, First = new DateTime(2026, 1, 2), Last = new DateTime(2025, 1, 2), IsRed = true }
            }{{query}}.ToExcel()
            """);

        var sheet = file.Worksheet(1);
        Assert.Equal("Total", sheet.Cell(5, 1).Value);
        AssertTotal(2, "SUBTOTAL(109,B2:B4)", -1.7);
        AssertTotal(3, "SUBTOTAL(101,C2:C4)", 4.5);
        AssertTotal(4, "SUBTOTAL(103,D2:D4)", 1);
        AssertTotal(5, "SUBTOTAL(105,E2:E4)", new DateTime(2025, 1, 2).ToOADate());
        AssertTotal(6, "SUBTOTAL(104,F2:F4)", new DateTime(2026, 1, 2, 12, 0, 0).ToOADate());
        AssertTotal(7, "SUBTOTAL(109,G2:G4)", 1.25);
        AssertTotal(8, "SUBTOTAL(109,H2:H4)", 1);
        AssertTotal(9, "SUBTOTAL(103,I2:I4)", 1);
        Assert.True(sheet.Cell(5, 10).IsEmpty());
        Assert.True(sheet.Cell(5, 11).IsEmpty());
        Assert.All(Enumerable.Range(1, 9), column => Assert.True(sheet.Cell(5, column).Style.Font.Bold));
        Assert.All(Enumerable.Range(1, 11), column =>
            Assert.Equal(ClosedXML.Excel.XLFillPatternValues.None, sheet.Cell(5, column).Style.Fill.PatternType));
        Assert.Equal("0.00", sheet.Cell(5, 2).Style.NumberFormat.Format);
        Assert.Equal(0xFF000000, unchecked((uint)sheet.Cell(5, 2).Style.Font.FontColor.Color.ToArgb()));
        Assert.Equal([0, 14, 22, 46], new[] { 4, 5, 6, 7 }.Select(column => sheet.Cell(5, column).Style.NumberFormat.NumberFormatId));
        Assert.Equal("A1:K4", sheet.AutoFilter.Range.RangeAddress.ToString());

        void AssertTotal(int column, string formula, double value)
        {
            var cell = sheet.Cell(5, column);
            Assert.Equal(formula, cell.FormulaA1);
            Assert.Equal(value, cell.CachedValue.GetUnifiedNumber());
        }
    }

    [Theory]
    [InlineData("", "Total", "", 1)]
    [InlineData("TotalLabel = \"Totaal\"", "Totaal", "", 1)]
    [InlineData("TotalLabel = \"\"", "", "", 1)]
    [InlineData("", "Total", "IsHidden = true", 2)]
    [InlineData("", "", "Total = ExcelTotal.Count", 2)]
    public void Total_label_goes_in_the_first_visible_column(string classArguments, string label, string firstColumn, int labelColumn)
    {
        using var file = Export($$"""
            [ExcelClass({{classArguments}})] public class Row
            {
                [ExcelColumn({{firstColumn}})] public string A { get; set; } = "a";
                [ExcelColumn] public string B { get; set; } = "b";
                [ExcelColumn(Total = ExcelTotal.Sum)] public int C { get; set; } = 1;
            }
            """, "new[] { new Row() }.ToExcel()");

        var cells = Enumerable.Range(1, 2).Where(column => !file.Worksheet(1).Cell(3, column).HasFormula);
        Assert.All(cells, column => Assert.Equal(column == labelColumn ? label : "", file.Worksheet(1).Cell(3, column).GetString()));
        Assert.True(file.Worksheet(1).Cell(3, 3).HasFormula);
    }

    [Theory]
    [InlineData("Total = ExcelTotal.Sum", "new Row[0]", 1)]
    [InlineData("Total = ExcelTotal.None", "new[] { new Row() }", 2)]
    [InlineData("", "new[] { new Row() }", 2)]
    public void No_totals_row_without_items_or_totals(string column, string items, int expectedRows)
    {
        using var file = Export(
            $$"""[ExcelClass] public class Row { [ExcelColumn] public string A { get; set; } = "a"; [ExcelColumn({{column}})] public int B { get; set; } }""",
            items + ".ToExcel()");

        Assert.Equal(expectedRows, file.Worksheet(1).LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void Automatic_width_leaves_room_for_totals()
    {
        using var file = Export("""
            [ExcelClass(AutoSizeColumns = true)] public class Row
            {
                [ExcelColumn(Name = "A", Format = "#,##0.00")] public double Normal { get; set; } = 900000;
                [ExcelColumn(Name = "B", Format = "#,##0.00", Total = ExcelTotal.Sum)] public double Total { get; set; } = 900000;
            }
            """, "Enumerable.Range(1, 1000).Select(_ => new Row()).ToExcel()");

        Assert.True(file.Worksheet(1).Column(2).Width > file.Worksheet(1).Column(1).Width + 3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?")]
    public void Identifiers_characters_and_unsigned_numbers_are_supported(string nullable)
    {
        using var file = Export($$"""
            [ExcelClass(AutoSizeColumns = true)] public class Row
            {
                [ExcelColumn(Total = ExcelTotal.Count)] public Guid{{nullable}} Id { get; set; }
                [ExcelColumn] public char{{nullable}} Letter { get; set; }
                [ExcelColumn(Total = ExcelTotal.Sum)] public uint{{nullable}} A { get; set; }
                [ExcelColumn] public ushort{{nullable}} B { get; set; }
                [ExcelColumn(Format = "0.0")] public ulong{{nullable}} C { get; set; }
                [ExcelColumn] public sbyte{{nullable}} D { get; set; }
            }
            """, """
            new[] { new Row { Id = new Guid("11111111-2222-3333-4444-aabbccddeeff"), Letter = '&', A = uint.MaxValue, B = 7, C = 123456789012345, D = -7 }, new Row() }.ToExcel()
            """);

        var sheet = file.Worksheet(1);
        Assert.Equal("11111111-2222-3333-4444-aabbccddeeff", sheet.Cell(2, 1).Value);
        Assert.Equal("&", sheet.Cell(2, 2).Value);
        Assert.Equal([uint.MaxValue, 7, 123456789012345, -7], Enumerable.Range(3, 4).Select(column => sheet.Cell(2, column).Value.GetNumber()));
        Assert.True(sheet.Cell(3, 2).IsEmpty());
        Assert.Equal(nullable.Length > 0, sheet.Cell(3, 1).IsEmpty());
        Assert.Equal(nullable.Length > 0, sheet.Cell(3, 5).IsEmpty());
        Assert.Equal(nullable.Length > 0 ? 1 : 2, sheet.Cell(4, 1).CachedValue);
        Assert.InRange(sheet.Column(1).Width, 33, 45);
    }

    [Fact]
    public void Classes_follow_the_defaults_of_the_project_unless_they_differ()
    {
        using var file = Export("""
            [ExcelClass] public class Follows
            {
                [ExcelColumn] public string A { get; set; } = "a value that is wider than the default column";
                [ExcelColumn(Total = ExcelTotal.Sum)] public int B { get; set; }
            }
            [ExcelClass(FontName = "Consolas", AutoSizeColumns = false, FreezeHeader = false, AutoFilter = false, WrapText = false, HeaderBackgroundColor = null, TotalLabel = "Sum")]
            public class Differs
            {
                [ExcelColumn] public string A { get; set; } = "a value that is wider than the default column";
                [ExcelColumn(Total = ExcelTotal.Sum)] public int B { get; set; }
            }
            """, """
            Create(workbook =>
            {
                workbook.AddSheet("Follows", new[] { new Follows() });
                workbook.AddSheet("Differs", new[] { new Differs() });
            })
            """, """
            [assembly: ExcelDefaults(FontName = "Arial", FontSize = 14, AutoSizeColumns = true, FreezeHeader = true, AutoFilter = true,
                WrapText = true, HeaderBackgroundColor = "#1F4E79", HeaderTextColor = ExcelColors.White, TotalLabel = "Totaal")]
            """);

        var follows = file.Worksheet("Follows");
        var differs = file.Worksheet("Differs");
        Assert.Equal(("Arial", 14d), (follows.Cell(2, 1).Style.Font.FontName, follows.Cell(2, 1).Style.Font.FontSize));
        Assert.Equal(("Consolas", 14d), (differs.Cell(2, 1).Style.Font.FontName, differs.Cell(2, 1).Style.Font.FontSize));
        Assert.True(follows.Column(1).Width > 40);
        Assert.True(differs.Column(1).Width < 20);
        Assert.Equal((1, 0), (follows.SheetView.SplitRow, differs.SheetView.SplitRow));
        Assert.Equal((true, false), (follows.AutoFilter.IsEnabled, differs.AutoFilter.IsEnabled));
        Assert.Equal((true, false), (follows.Cell(2, 1).Style.Alignment.WrapText, differs.Cell(2, 1).Style.Alignment.WrapText));
        Assert.Equal("FF1F4E79", follows.Cell(1, 1).Style.Fill.BackgroundColor.Color.ToArgb().ToString("X8", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(ClosedXML.Excel.XLFillPatternValues.None, differs.Cell(1, 1).Style.Fill.PatternType);
        Assert.Equal(-1, differs.Cell(1, 1).Style.Font.FontColor.Color.ToArgb());
        Assert.Equal(("Totaal", "Sum"), (follows.Cell(3, 1).GetString(), differs.Cell(3, 1).GetString()));
    }

    [Fact]
    public void Default_formats_apply_to_the_values_they_are_meant_for()
    {
        using var file = Export("""
            [ExcelClass] public class Row
            {
                [ExcelColumn(Total = ExcelTotal.Max)] public DateTime? Date { get; set; }
                [ExcelColumn] public DateTimeOffset Offset { get; set; } = new DateTimeOffset(2026, 12, 28, 14, 5, 0, TimeSpan.Zero);
                [ExcelColumn(Total = ExcelTotal.Sum)] public decimal Decimal { get; set; } = 1234.5m;
                [ExcelColumn(Total = ExcelTotal.Count)] public double? Double { get; set; } = 1.5;
                [ExcelColumn] public float Float { get; set; } = 1.5f;
                [ExcelColumn] public int Whole { get; set; } = 2026;
                [ExcelColumn] public TimeSpan Time { get; set; } = TimeSpan.FromHours(1);
                [ExcelColumn(Format = "yyyy")] public DateTime OwnDate { get; set; } = new DateTime(2026, 12, 28);
                [ExcelColumn(Format = "0.0")] public decimal OwnDecimal { get; set; } = 1;
                [ExcelColumn(Format = null)] public DateTime NormalDate { get; set; } = new DateTime(2026, 12, 28);
                [ExcelColumn(Format = null)] public decimal NormalDecimal { get; set; } = 1;
                [ExcelColumn, ExcelStyleWhen(nameof(IsLate), Bold = true)] public DateTime Styled { get; set; } = new DateTime(2026, 12, 28);
                public bool IsLate => true;
            }
            """, """
            Create(workbook => workbook.AddSheet("Rows", new[]
            {
                new Row { Date = new DateTime(2026, 12, 28) },
                new Row { Date = new DateTime(2026, 12, 28, 14, 5, 0) }
            }))
            """, """
            [assembly: ExcelDefaults(DateFormat = "dd-MM-yyyy", DateTimeFormat = "dd-MM-yyyy HH:mm", DecimalFormat = "#,##0.00")]
            """);

        var sheet = file.Worksheet(1);
        Assert.Equal(
            ["dd-MM-yyyy", "dd-MM-yyyy HH:mm", "#,##0.00", "#,##0.00", "#,##0.00", "", "", "yyyy", "0.0", "", "", "dd-MM-yyyy"],
            Enumerable.Range(1, 12).Select(column => sheet.Cell(2, column).Style.NumberFormat.Format));
        Assert.Equal([0, 46, 14, 0], new[] { 6, 7, 10, 11 }.Select(column => sheet.Cell(2, column).Style.NumberFormat.NumberFormatId));
        Assert.Equal("dd-MM-yyyy HH:mm", sheet.Cell(3, 1).Style.NumberFormat.Format);
        Assert.Equal(["dd-MM-yyyy HH:mm", "#,##0.00", ""], new[] { 1, 3, 4 }.Select(column => sheet.Cell(4, column).Style.NumberFormat.Format));
        Assert.Equal(new DateTime(2026, 12, 28, 14, 5, 0), sheet.Cell(3, 1).GetDateTime());
        Assert.True(sheet.Cell(2, 12).Style.Font.Bold);
        Assert.Equal(0, sheet.Cell(1, 1).Style.NumberFormat.NumberFormatId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?")]
    public void The_default_date_format_applies_to_DateOnly(string nullable)
    {
        using var file = Export($$"""
            [ExcelClass] public class Row
            {
                [ExcelColumn] public DateOnly{{nullable}} Date { get; set; } = new DateOnly(2026, 12, 28);
                [ExcelColumn] public TimeOnly{{nullable}} Time { get; set; } = new TimeOnly(14, 5);
            }
            """, """
            Create(workbook => workbook.AddSheet("Rows", new[] { new Row() }))
            """, """
            [assembly: ExcelDefaults(DateFormat = "dd-MM-yyyy", DateTimeFormat = "dd-MM-yyyy HH:mm")]
            """);

        Assert.Equal("dd-MM-yyyy", file.Worksheet(1).Cell(2, 1).Style.NumberFormat.Format);
        Assert.Equal(21, file.Worksheet(1).Cell(2, 2).Style.NumberFormat.NumberFormatId);
    }

    [Fact]
    public void Default_formats_of_a_class_go_before_those_of_the_project()
    {
        using var file = Export("""
            [ExcelClass(DateFormat = null, DateTimeFormat = "dd-MM-yyyy", DecimalFormat = "0.0")] public class Row
            {
                [ExcelColumn] public DateTime Date { get; set; } = new DateTime(2026, 12, 28);
                [ExcelColumn] public DateTime HiddenTime { get; set; } = new DateTime(2026, 12, 28, 14, 5, 0);
                [ExcelColumn] public decimal Price { get; set; } = 1;
            }
            """, """
            Create(workbook => workbook.AddSheet("Rows", new[] { new Row() }))
            """, """
            [assembly: ExcelDefaults(DateFormat = "yyyy", DateTimeFormat = "yyyy HH:mm", DecimalFormat = "0.000")]
            """);

        var sheet = file.Worksheet(1);
        Assert.Equal(14, sheet.Cell(2, 1).Style.NumberFormat.NumberFormatId);
        Assert.Equal("dd-MM-yyyy", sheet.Cell(2, 2).Style.NumberFormat.Format);
        Assert.Equal(14, sheet.Cell(2, 2).GetDateTime().Hour);
        Assert.Equal("0.0", sheet.Cell(2, 3).Style.NumberFormat.Format);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Columns_are_wide_enough_for_long_default_date_formats(bool autoSize)
    {
        const string longFormat = "dddd d mmmm yyyy";
        var dates = GetWidth($"DateFormat = \"{longFormat}\"", "new DateTime(2026, 12, 28)");
        var times = GetWidth($"DateTimeFormat = \"{longFormat} hh:mm\"", "new DateTime(2026, 12, 28, 14, 5, 0)");
        var normal = GetWidth("", "new DateTime(2026, 12, 28)");

        Assert.True(dates > normal + 5, $"{dates} {normal}");
        Assert.True(times > dates, $"{times} {dates}");

        double GetWidth(string settings, string value)
        {
            using var file = Export($$"""
                [ExcelClass(AutoSizeColumns = {{(autoSize ? "true" : "false")}})]
                public class Row { [ExcelColumn] public DateTime Date { get; set; } = {{value}}; }
                """, """
                Create(workbook => workbook.AddSheet("Rows", new[] { new Row() }))
                """, $"[assembly: ExcelDefaults({settings})]");
            return file.Worksheet(1).Column(1).Width;
        }
    }

    [Fact]
    public void Wrap_text_of_a_column_goes_before_that_of_the_class()
    {
        using var file = Export("""
            [ExcelClass(WrapText = true)] public class Row
            {
                [ExcelColumn] public string A { get; set; } = "a";
                [ExcelColumn(WrapText = false)] public string B { get; set; } = "b";
                [ExcelColumn(WrapText = true)] public string C { get; set; } = "c";
            }
            """, "new[] { new Row() }.ToExcel()");

        Assert.Equal([true, false, true], Enumerable.Range(1, 3).Select(column => file.Worksheet(1).Cell(2, column).Style.Alignment.WrapText));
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
                [ExcelColumn(Name = "a")] public TimeOnly Time { get; set; } = new TimeOnly(23, 59, 59);
                [ExcelColumn(Name = "b")] public DateOnly Date { get; set; } = new DateOnly(2024, 12, 24);
                [ExcelColumn(Name = "c")] public DateTimeOffset Moment { get; set; } = new DateTimeOffset(2024, 12, 24, 13, 30, 0, TimeSpan.Zero);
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
            [ExcelColumn(Name = "Long header")] public int Header { get; set; }
            [ExcelColumn(Name = "Long header ", HorizontalAlignment = ExcelHorizontalAlignment.Center)] public int Centered { get; set; }
            [ExcelColumn(Name = "a")] public string Data { get; set; } = "A much longer value";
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
            using ExcelGen;
            namespace Demo
            {
                public enum Kind { A }
                [ExcelClass] public class Row
                {
                    [ExcelColumn] public string Name { get; set; }
                    [ExcelColumn] public Kind? Kind { get; set; }
                    [ExcelColumn] public System.Version Unsupported { get; set; }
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
            using ExcelGen;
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

    private static ClosedXML.Excel.XLWorkbook Export(string models, string workbook, string assemblyAttribute = "")
    {
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using ExcelGen;
            {{assemblyAttribute}}
            namespace Demo;
            {{models}}
            public static class Program
            {
                public static ExcelWorkbook Run() => {{workbook}};

                private static ExcelWorkbook Create(Action<ExcelWorkbook> addSheets)
                {
                    var workbook = new ExcelWorkbook();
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
