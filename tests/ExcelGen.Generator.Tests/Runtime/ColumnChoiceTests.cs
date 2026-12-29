using System.IO.Compression;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

public sealed class ColumnChoiceTests
{
    private const string ClassSettings =
        "[ExcelClass(AutoSizeColumns = true, AutoFilter = true, FreezeHeader = true, HeaderBackgroundColor = \"#1F4E79\", DateFormat = \"dd-MM-yyyy\")] " +
        "[ExcelStyleWhen(nameof(IsOld), TextColor = \"#808080\")]";

    private const string OtherColumns = """
        [ExcelColumn(Name = "Full name", Width = 30)] public string Name { get; set; } = "Ann";
        [ExcelColumn(Total = ExcelTotal.Sum, Format = "0.00", BackgroundColor = "#DDEBF7")] public decimal Price { get; set; } = 12.5m;
        [ExcelColumn(IsHidden = true)] public DateTime Date { get; set; } = new DateTime(2026, 12, 29);
        [ExcelColumn, ExcelStyleWhen(nameof(IsOld), Bold = true)] public Kind Kind { get; set; }
        [ExcelColumn(TrueText = "Yes", FalseText = "No")] public bool? IsPaid { get; set; } = true;
        [ExcelColumn(WrapText = true, HorizontalAlignment = ExcelHorizontalAlignment.Center)] public Uri Link { get; set; } = new Uri("https://example.com");
        """;

    private const string Models = $$"""
        public enum Kind { New, Old }
        {{ClassSettings}} public class Full
        {
            [ExcelColumn(Total = ExcelTotal.Average)] public int Salary { get; set; } = 4000;
            {{OtherColumns}}
            [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool IsOld { get; set; } = true;
        }
        {{ClassSettings}} public class Partial
        {
            {{OtherColumns}}
            public bool IsOld { get; set; } = true;
        }
        [ExcelClass] public class Row
        {
            [ExcelColumn] public string Name { get; set; } = "Ann";
            [ExcelColumn(IsHidden = true)] public string Phone { get; set; } = "0123";
            [ExcelColumn(Total = ExcelTotal.Sum)] public int Salary { get; set; } = 4000;
            [ExcelColumn] public int Age { get; set; } = 40;
        }
        [ExcelClass(AllowOrderGaps = true, AutoFilter = true)] public class Gaps
        {
            [ExcelColumn(Order = 5)] public int E { get; set; } = 5;
            [ExcelColumn(Order = 2)] public int B { get; set; } = 2;
            [ExcelColumn(Order = 4)] public int D { get; set; } = 4;
        }
        public class Manager : Row { }
        [ExcelClass(TotalLabel = "To\r\ntal \"all\"")] public class Texts
        {
            [ExcelColumn(Name = "First\r\n\"line\" \\ \nlast")] public string Name { get; set; } = "Ann";
            [ExcelColumn(TrueText = "Y\r\nes", FalseText = "\n")] public bool IsPaid { get; set; } = true;
            [ExcelColumn(Total = ExcelTotal.Sum, Format = "0.0\"\r\n x\"")] public int Amount { get; set; } = 1;
        }
        """;

    [Fact]
    public void An_export_without_changes_is_the_same_as_a_normal_export() =>
        AssertSameFile("Create<Full>().ToExcel(\"Rows\")", "Create<Full>().ToExcel(columns => { }, \"Rows\")");

    [Fact]
    public void Removing_columns_gives_the_same_file_as_a_class_without_them() =>
        AssertSameFile(
            "Create<Partial>().ToExcel(\"Rows\")",
            "Create<Full>().ToExcel(columns => { columns.Salary.Remove(); columns.IsOld.Remove(); }, \"Rows\")");

    [Fact]
    public void Every_combination_of_removed_columns_gives_the_same_file_as_a_class_without_them()
    {
        string[] names = ["Name", "Price", "Date", "Kind", "IsPaid", "Link"];
        var columns = OtherColumns.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(names.Length, columns.Length);
        var combinations = Enumerable.Range(1, (1 << names.Length) - 1).ToArray();
        var classes = combinations.Select(kept =>
            $"{ClassSettings} public class Only{kept} {{ public bool IsOld => true; {string.Join(' ', columns.Where((_, index) => IsKept(kept, index)))} }}");
        var expected = combinations.Select(static kept => $"workbook.AddSheet(\"{kept}\", Create<Only{kept}>());");
        var actual = combinations.Select(kept =>
            $"workbook.AddSheet(\"{kept}\", Create<Partial>(), columns => {{ {string.Concat(names.Where((_, index) => !IsKept(kept, index)).Select(static name => $"columns.{name}.Remove(); "))}}});");

        AssertSameFile(
            $"Create(workbook => {{ {string.Concat(expected)} }})",
            $"Create(workbook => {{ {string.Concat(actual)} }})",
            string.Concat(classes));

        static bool IsKept(int kept, int index) => (kept & (1 << index)) != 0;
    }

    [Fact]
    public void Works_the_same_for_rows_that_come_in_asynchronously()
    {
        Assert.SkipUnless(
            typeof(ExcelWorkbook).Assembly.GetCustomAttributes(false).OfType<TargetFrameworkAttribute>().Single()
                .FrameworkName.StartsWith(".NETCoreApp", StringComparison.Ordinal),
            "The build for older frameworks does not read rows asynchronously.");
        const string choices = "columns => { columns.Salary.Remove(); columns.Name.Header = \"Naam\"; columns.IsOld.IsHidden = true; }, \"Rows\"";

        AssertSameFile($"Create<Full>().ToExcel({choices})", $"ReadAsync(Create<Full>()).ToExcel({choices})");
    }

    [Fact]
    public void Columns_can_be_renamed_hidden_and_shown()
    {
        using var file = Open("""
            Create<Row>().ToExcel(columns =>
            {
                columns.Name.Header += " (" + columns.Phone.IsHidden + ")";
                columns.Phone.IsHidden = false;
                columns.Salary.IsHidden = true;
                columns.Age.Header = "Name";
            })
            """);

        var sheet = file.Worksheet("Row");
        Assert.Equal(["Name (True)", "Phone", "Salary", "Name"], sheet.Row(1).CellsUsed().Select(static cell => cell.GetString()));
        Assert.Equal([false, false, true, false], Enumerable.Range(1, 4).Select(column => sheet.Column(column).IsHidden));
        Assert.Equal(4000, sheet.Cell(2, 3).GetDouble());
        Assert.Equal("SUBTOTAL(109,C2:C3)", sheet.Cell(4, 3).FormulaA1);
    }

    [Fact]
    public void The_totals_row_follows_the_columns_that_are_left()
    {
        using var file = Open("""
            Create(workbook =>
            {
                workbook.AddSheet("First removed", Create<Row>(), columns => columns.Name.Remove());
                workbook.AddSheet("First hidden", Create<Row>(), columns => { columns.Name.IsHidden = true; columns.Phone.IsHidden = false; });
                workbook.AddSheet("Total first", Create<Row>(), columns => { columns.Name.Remove(); columns.Phone.Remove(); });
                workbook.AddSheet("No totals", Create<Row>(), columns => columns.Salary.Remove());
            })
            """);

        // The phone number stays hidden, so the total itself is in the first visible column.
        Assert.Equal((2, ""), Find("First removed"));
        Assert.Equal((3, "Total"), Find("First hidden"));
        Assert.Equal((1, ""), Find("Total first"));
        Assert.Equal(3, file.Worksheet("No totals").LastRowUsed()!.RowNumber());
        Assert.DoesNotContain("4000", file.Worksheet("No totals").CellsUsed().Select(static cell => cell.GetString()));

        (int Column, string Label) Find(string name)
        {
            var row = file.Worksheet(name).Row(4);
            return (row.CellsUsed(static cell => cell.HasFormula).Single().Address.ColumnNumber,
                string.Concat(row.CellsUsed(static cell => !cell.HasFormula).Select(static cell => cell.GetString())));
        }
    }

    [Fact]
    public void Gaps_between_columns_stay()
    {
        using var file = Open("Create<Gaps>().ToExcel(columns => columns.D.Remove())");

        var sheet = file.Worksheet(1);
        Assert.Equal(["B", "", "E"], new[] { 2, 3, 4 }.Select(column => sheet.Cell(1, column).GetString()));
        Assert.Equal("B1:D3", sheet.AutoFilter.Range.RangeAddress.ToString());
    }

    [Fact]
    public void Choices_only_apply_to_their_own_sheet_and_also_work_for_derived_classes()
    {
        using var file = Open("""
            Create(workbook =>
            {
                Action<Row_ExcelColumns> withoutSalary = columns => columns.Salary.Remove();
                workbook.AddSheet("Rows", Create<Row>(), withoutSalary);
                workbook.AddSheet("Managers", Create<Manager>(), withoutSalary);
                workbook.AddSheet("All", Create<Row>());
            })
            """);

        Assert.Equal([3, 3, 4], file.Worksheets.Select(static sheet => sheet.Row(1).CellsUsed().Count()));
    }

    [Theory]
    [InlineData("columns.Age.Header = \"NAME\"", typeof(InvalidOperationException), "Two columns have the header 'NAME'")]
    [InlineData("columns.Age.Header = \" \"", typeof(ArgumentException), "cannot be empty")]
    [InlineData("columns.Name.Remove(); columns.Phone.Remove(); columns.Salary.Remove(); columns.Age.Remove()", typeof(InvalidOperationException), "All columns are removed")]
    public void Mistakes_are_reported_before_saving(string choices, Type exceptionType, string message)
    {
        var run = Compile($"Create<Row>().ToExcel(columns => {{ {choices}; }})");

        var exception = Assert.Throws(exceptionType, () => { run(); });
        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("saved.Remove()")]
    [InlineData("saved.IsHidden = true")]
    [InlineData("saved.Header = \"X\"")]
    public void Columns_cannot_be_changed_afterwards(string change)
    {
        var run = Compile($$"""
            Create(workbook =>
            {
                ExcelColumnSettings saved = null!;
                workbook.AddSheet("Rows", Create<Row>(), columns => saved = columns.Name);
                {{change}};
            })
            """);

        Assert.Contains("inside the call", Assert.Throws<InvalidOperationException>(() => { run(); }).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Texts_with_line_breaks_and_quotes_stay_the_same() =>
        AssertSameFile("Create<Texts>().ToExcel()", "Create<Texts>().ToExcel(columns => { })");

    [Fact]
    public void A_failing_choice_adds_no_sheet_and_the_workbook_stays_usable()
    {
        using var file = Open("""
            Create(workbook =>
            {
                try { workbook.AddSheet("Rows", Create<Row>(), columns => throw new NotSupportedException()); }
                catch (NotSupportedException) { }
                workbook.AddSheet("Rows", Create<Row>(), columns => columns.Salary.Remove());
            })
            """);

        Assert.Equal("Rows", Assert.Single(file.Worksheets).Name);
    }

    [Fact]
    public void A_workbook_can_be_saved_several_times_and_at_the_same_time()
    {
        var workbook = Compile("Create<Full>().ToExcel(columns => { columns.Salary.Remove(); columns.Name.Header = \"Naam\"; })")();
        var expected = workbook.ToByteArray();

        var files = new byte[50][];
        Parallel.For(0, files.Length, index => files[index] = workbook.ToByteArray());

        Assert.All(files, file => Assert.Equal(expected, file));
    }

    [Fact]
    public void Columns_named_like_members_of_every_class_give_no_warnings()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Row
            {
                [ExcelColumn] public new int GetType { get; set; }
                [ExcelColumn] public new int ToString { get; set; }
                [ExcelColumn] public new int Equals { get; set; }
                [ExcelColumn] public new int GetHashCode { get; set; }
                [ExcelColumn] public new int MemberwiseClone { get; set; }
            }
            """);

        Assert.DoesNotContain(
            result.UpdatedCompilation.GetDiagnostics(TestContext.Current.CancellationToken),
            static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Choices_cannot_be_null()
    {
        var run = Compile("Create<Row>().ToExcel((Action<Row_ExcelColumns>)null!)");

        Assert.Equal("columns", Assert.Throws<ArgumentNullException>(() => { run(); }).ParamName);
    }

    [Fact]
    public void Existing_calls_and_unusual_names_keep_working_in_old_versions_of_C()
    {
        var result = GeneratorTestHarness.Run("""
            using System.Collections.Generic;
            using ExcelGen;
            namespace Demo
            {
                [ExcelClass] public class Row
                {
                    [ExcelColumn] public int Runtime { get; set; }
                    [ExcelColumn] public int ExcelColumnSettings { get; set; }
                    [ExcelColumn] public int @class { get; set; }
                    [ExcelColumn] public bool? columns { get; set; }
                    [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Number)] public bool? settings { get; set; }
                }
                public static class Program
                {
                    public static void Run(List<Row> rows, ExcelWorkbook workbook)
                    {
                        rows.ToExcel();
                        rows.ToExcel(null);
                        rows.ToExcel(default);
                        rows.ToExcel("Rows");
                        rows.ToExcel(sheetName: null);
                        rows.ToExcel(columns => columns.@class.Remove());
                        rows.ToExcel(Choose, "Rows");
                        workbook.AddSheet("Rows", rows);
                        workbook.AddSheet("Rows", rows, Choose);
                    }
                    private static void Choose(Row_ExcelColumns columns) => columns.Runtime.IsHidden = true;
                }
            }
            """, LanguageVersion.CSharp7_3);

        result.Compiles();
    }

    private static void AssertSameFile(string expected, string actual, string models = "")
    {
        var expectedParts = ReadParts(expected, models);
        var actualParts = ReadParts(actual, models);
        Assert.Equal(expectedParts.Keys, actualParts.Keys);
        Assert.All(expectedParts, part => Assert.Equal(part.Value, actualParts[part.Key]));
    }

    private static SortedDictionary<string, string> ReadParts(string workbook, string models)
    {
        using var stream = new MemoryStream(Save(Compile(workbook, models)()));
        using var archive = new ZipArchive(stream);
        var parts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            parts.Add(entry.FullName, reader.ReadToEnd());
        }

        return parts;
    }

    // Rows that come in asynchronously cannot be saved synchronously. Everything here completes immediately.
    private static byte[] Save(ExcelWorkbook workbook) => workbook.ToByteArrayAsync(cancellationToken: CancellationToken.None).GetAwaiter().GetResult();

    private static ClosedXML.Excel.XLWorkbook Open(string workbook) => ExcelFile.Open(Compile(workbook)());

    private static Func<ExcelWorkbook> Compile(string workbook, string models = "")
    {
        var usesAsync = workbook.Contains("ReadAsync", StringComparison.Ordinal);
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using ExcelGen;
            namespace Demo;
            {{Models}}
            {{models}}
            public static class Program
            {
                public static ExcelWorkbook Run() => {{workbook}};

                private static List<T> Create<T>() where T : new() => new List<T> { new T(), new T() };

                private static ExcelWorkbook Create(Action<ExcelWorkbook> addSheets)
                {
                    var workbook = new ExcelWorkbook();
                    addSheets(workbook);
                    return workbook;
                }

                {{(usesAsync ? "private static async IAsyncEnumerable<T> ReadAsync<T>(IEnumerable<T> items) { await Task.CompletedTask; foreach (var item in items) yield return item; }" : string.Empty)}}
            }
            """);
        result.Compiles();

        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly).Success);
        assembly.Position = 0;
        return new AssemblyLoadContext("Choices", isCollectible: true)
            .LoadFromStream(assembly)
            .GetType("Demo.Program")!
            .GetMethod("Run")!
            .CreateDelegate<Func<ExcelWorkbook>>();
    }
}
