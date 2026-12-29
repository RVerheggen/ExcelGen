using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

public sealed partial class FormulaTests
{
    private const string OrderLine = """
        [ExcelClass] public class OrderLine
        {
            [ExcelColumn] public decimal Price { get; set; } = 2.5m;
            [ExcelColumn] public int Quantity { get; set; } = 4;
            [ExcelColumn(Formula = "{Price} * {Quantity}", Total = ExcelTotal.Sum)] public decimal Amount => Price * Quantity;
        }
        """;

    private const string AllTypes = """
        public enum Size { Small, Large }
        [ExcelClass(AutoSizeColumns = true)] [ExcelStyleWhen(nameof(IsLarge), TextColor = "#808080")] public class AllTypes
        {
            private static int count;
            private readonly int number = ++count;
            public bool IsLarge => number % 2 == 0;
            [ExcelColumn] public int A => number;
            [ExcelColumn(Order = 4 FORMULA("{A} + 1"))] public long Long => number + 1;
            [ExcelColumn(Order = 5 FORMULA("{A} * 1.5"), Format = "0.00")] public double Double => number * 1.5;
            [ExcelColumn(Order = 6 FORMULA("{A} / 4"), BackgroundColor = "#DDEBF7")] public float Float => number / 4f;
            [ExcelColumn(Order = 7 FORMULA("{Long} & \" x \"")), ExcelStyleWhen(nameof(IsLarge), Bold = true)] public string Text => number + 1 + " x ";
            [ExcelColumn(Order = 8 FORMULA("{A} > 1"))] public bool Bool => number > 1;
            [ExcelColumn(Order = 9 FORMULA("DATE(2026, 1, {A})"))] public DateTime Date => new DateTime(2026, 1, number);
            [ExcelColumn(Order = 10 FORMULA("{A} + 0.5"))] public DateTime? DateTime => new DateTime(1899, 12, 30).AddDays(number + 40000.5);
            [ExcelColumn(Order = 11 FORMULA("{A} / 24"))] public TimeSpan Time => TimeSpan.FromHours(number);
            [ExcelColumn(Order = 12 FORMULA("IF({A} > 1, \"Large\", \"Small\")"))] public Size Size => number > 1 ? Size.Large : Size.Small;
            [ExcelColumn(Order = 13 FORMULA("\"6f9619ff-8b86-d011-b42d-00c04fc964ff\""))] public Guid Guid => new Guid("6f9619ff-8b86-d011-b42d-00c04fc964ff");
        }
        """;

    [Fact]
    public void Cells_have_the_formula_and_the_value()
    {
        var sheet = ReadSheet(OrderLine, "Create<OrderLine>().ToExcel()");

        Assert.Contains("<row r=\"2\"><c><v>2.5</v></c><c><v>4</v></c><c><f>A2 * B2</f><v>10.0</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<f>A3 * B3</f><v>10.0</v>", sheet, StringComparison.Ordinal);
        Assert.Contains("<f>SUBTOTAL(109,C2:C3)</f><v>20</v>", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void A_formula_changes_nothing_else_for_any_type()
    {
        var with = GetParts(Regex.Replace(AllTypes, @"FORMULA\((""(\\""|[^""])*"")\)", ", Formula = $1", RegexOptions.None, TimeSpan.FromSeconds(1)));
        var without = GetParts(Regex.Replace(AllTypes, @"FORMULA\((""(\\""|[^""])*"")\)", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)));

        Assert.Equal(20, FormulaPattern().Count(with["xl/worksheets/sheet1.xml"]));
        Assert.Equal(without.Keys, with.Keys);
        // Only texts with spaces at the start or end are written differently.
        Assert.All(without, part => Assert.Equal(
            part.Value.Replace(" t=\"inlineStr\"><is><t xml:space=\"preserve\">", " t=\"str\"><v>", StringComparison.Ordinal).Replace("</t></is>", "</v>", StringComparison.Ordinal),
            FormulaPattern().Replace(with[part.Key], string.Empty)));

        static SortedDictionary<string, string> GetParts(string models) =>
            TestExport.ReadParts(TestExport.Compile(models, "Create<AllTypes>().ToExcel()")());
    }

    [Fact]
    public void Another_program_calculates_the_same_values()
    {
        const string models = """
            [ExcelClass] public class Row
            {
                [ExcelColumn] public decimal Price { get; set; } = 7.5m;
                [ExcelColumn] public int Quantity { get; set; } = 12;
                [ExcelColumn(Formula = "= IF({Quantity} > 10, \"many <&> é\", \"few\")")] public string Label => "many <&> é";
                [ExcelColumn(Formula = "ROUND({Price}*{Quantity}*1.21,1)")] public decimal Total => 108.9m;
                [ExcelColumn(Formula = "SUM({Price}:{Quantity})\r\n+{Total}%")] public decimal Range => 20.589m;
                [ExcelColumn(Formula = "MAX({1,2,3}) & \"{Price}\"")] public string Fixed => "3{Price}";
            }
            """;
        using var file = ExcelFile.Open(TestExport.Compile(models, "Create<Row>().ToExcel()")());
        var sheet = file.Worksheet(1);
        var stored = sheet.Range("C2:F3").Cells().Select(static cell => cell.CachedValue).ToArray();

        file.RecalculateAllFormulas();

        Assert.All(sheet.Range("C2:F3").Cells(), static cell => Assert.True(cell.HasFormula));
        Assert.Equal(stored, sheet.Range("C2:F3").Cells().Select(static cell => cell.Value));
    }

    [Fact]
    public void Null_gives_an_empty_cell_without_a_formula()
    {
        const string models = """
            [ExcelClass] public class Row
            {
                [ExcelColumn] public int? A { get; set; }
                [ExcelColumn(Formula = "{A} * 2")] public int? B => A * 2;
                [ExcelColumn(Formula = "\"\"")] public string? C => null;
                [ExcelColumn(Formula = "\"\"")] public string D => "";
            }
            """;

        var sheet = ReadSheet(models, "new[] { new Row(), new Row { A = 1 } }.ToExcel()");

        Assert.Contains("<row r=\"2\"><c/><c/><c/><c t=\"str\"><f>&quot;&quot;</f><v></v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<c><f>A3 * 2</f><v>2</v></c>", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void Formulas_follow_the_columns_of_an_export()
    {
        const string models = """
            [ExcelClass] public class Row
            {
                [ExcelColumn] public string Name { get; set; } = "Ann";
                [ExcelColumn] public int Price { get; set; } = 2;
                [ExcelColumn] public int Quantity { get; set; } = 3;
                [ExcelColumn(Formula = "{Price} * {Quantity}")] public int Amount => 6;
                [ExcelColumn(Formula = "{Amount} + 1")] public int Next => 7;
            }
            """;

        Assert.Equal(["B2 * C2", "D2 + 1"], GetFormulas("columns => { columns.Price.IsHidden = true; columns.Quantity.Header = \"Aantal\"; }"));
        Assert.Equal(["A2 * B2", "C2 + 1"], GetFormulas("columns => columns.Name.Remove()"));
        Assert.Equal(["C2 + 1"], GetFormulas("columns => columns.Quantity.Remove()"));
        Assert.Equal(["B2 * C2"], GetFormulas("columns => columns.Next.Remove()"));
        Assert.Empty(GetFormulas("columns => { columns.Amount.Remove(); }", "Next"));

        // The value stays when a cell that the formula needs is gone.
        Assert.Contains("<c><v>6</v></c><c><f>C2 + 1</f>", ReadSheet(models, "Create<Row>().ToExcel(columns => columns.Quantity.Remove())"), StringComparison.Ordinal);

        string[] GetFormulas(string choices, string? only = null)
        {
            var sheet = ReadSheet(models, $"Create<Row>().ToExcel({choices})");
            return [.. FormulaPattern().Matches(sheet).Select(static match => match.Groups["formula"].Value)
                .Where(static formula => formula.Contains('2', StringComparison.Ordinal) && !formula.Contains('3', StringComparison.Ordinal))
                .Where(formula => only == null || formula.Contains("+ 1", StringComparison.Ordinal))];
        }
    }

    [Fact]
    public void Formulas_use_the_order_of_the_columns_and_work_beyond_column_z()
    {
        const string models = """
            [ExcelClass(AllowOrderGaps = true)] public class Row
            {
                [ExcelColumn(Order = 3, Formula = "{Far} - {@class}")] public int Result => 1;
                [ExcelColumn(Order = 703)] public int Far => 3;
                [ExcelColumn(Order = 1)] public int @class => 2;
            }
            """;

        Assert.Contains("<f>AAA2 - A2</f>", ReadSheet(models, "Create<Row>().ToExcel()"), StringComparison.Ordinal);
    }

    [Fact]
    public void Rows_that_come_in_asynchronously_give_the_same_file()
    {
        Assert.SkipUnless(TestExport.SupportsAsync, "The build for older frameworks does not read rows asynchronously.");

        Assert.Equal(
            ReadSheet(OrderLine, "Create<OrderLine>().ToExcel()"),
            ReadSheet(OrderLine, "ReadAsync(Create<OrderLine>()).ToExcel()"));
    }

    [Fact]
    public void Classes_without_formulas_do_not_get_extra_code()
    {
        var result = GeneratorTestHarness.Run("using ExcelGen; namespace Demo; [ExcelClass] public class Row { [ExcelColumn(Formula = null)] public int Id { get; set; } }");

        result.Compiles();
        Assert.DoesNotContain(result.UpdatedCompilation.SyntaxTrees.Skip(1), static tree => tree.ToString().Contains("Formula", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", "it is empty")]
    [InlineData(" = ", "it is empty")]
    [InlineData("{Prise} * 2", "'Prise' is not a property with [ExcelColumn]")]
    [InlineData("{Secret} * 2", "'Secret' is not a property with [ExcelColumn]")]
    [InlineData("{Price, Quantity}", "'{Price, Quantity}' is not the name of a property")]
    [InlineData("IF({Price} > 1; 1; 2)", "arguments must be separated by ',' instead of ';'")]
    [InlineData("SUM({Price}", "a parenthesis is not closed")]
    [InlineData("SUM", null)]
    [InlineData("{Price})", "a parenthesis is closed but was never opened")]
    [InlineData("{Price", "a brace is not closed")]
    [InlineData("\"text", "a quote is not closed")]
    [InlineData("{Price} *", "a value is missing at the end")]
    [InlineData("{Price} */ 2", "a value is missing before '/ 2'")]
    [InlineData("{Price} {Quantity}", "an operator or comma is missing before '{Quantity}'")]
    [InlineData("{Price}5", "an operator or comma is missing before '5'")]
    [InlineData("A{Price}", "an operator or comma is missing before '{Price}'")]
    [InlineData("{Price} * 1,21", "decimals need a point")]
    [InlineData("{Price} == 2", "a value is missing before '= 2'")]
    [InlineData("[Price] * 2", "put property names in braces")]
    [InlineData("ROUND({Price})", "the number of arguments of ROUND must be 2, but is 1")]
    [InlineData("if({Price}, 1, 2, 3)", "the number of arguments of if must be 2 to 3, but is 4")]
    [InlineData("COUNTIF(1, 1)", "argument 1 of COUNTIF must be a cell or range")]
    [InlineData("SUMIF({Price}:{Quantity}, 1, 5)", "argument 3 of SUMIF must be a cell or range")]
    [InlineData("SUM({Price}:5)", "a range needs a cell on both sides")]
    [InlineData("SUM(1+{Price}:{Quantity})", null)]
    [InlineData("1.2.3", "'1.2.3' is not a number")]
    [InlineData("2x", "'2x' is not a number")]
    [InlineData("{1,2;3}", "do not have the same length")]
    [InlineData("'Rates'", "must be that of a sheet")]
    [InlineData("'My rates'!$B$1 * {Price}", null)]
    [InlineData("SUM({Price}, {Quantity}:{Quantity}, A:B, -3%, .5, 1E-3, #N/A, TRUE)", null)]
    [InlineData("COUNTIF({Price}:{Quantity}, \">1\") + NoSuchFunction()", null)]
    [InlineData("\u0001", "a tab or another control character")]
    [InlineData("{Price} +\t1", "a tab or another control character")]
    public void Mistakes_are_compiler_errors(string formula, string? problem)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Row
            {
                [ExcelColumn] public int Price { get; set; }
                [ExcelColumn] public int Quantity { get; set; }
                public int Secret { get; set; }
                [ExcelColumn(Formula = {{SymbolDisplay.FormatLiteral(formula, quote: true)}})] public int Result { get; set; }
            }
            """);

        if (problem == null)
            result.HasNoGeneratorDiagnostics();
        else
            Assert.Contains(problem, result.ErrorDiagnostic("EXCELGEN023").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{A}", "1", "1", "A: it uses its own column")]
    [InlineData("{B}", "{C}", "{A}", "A: it uses its own column through 'C'", "B: it uses its own column through 'A'", "C: it uses its own column through 'B'")]
    [InlineData("1", "SUM({A}:{C})", "1", "B: it uses its own column")]
    [InlineData("1", "{A}", "{A} + {B}")]
    [InlineData("SUM({C}:{B})", "1", "{B}")]
    public void Formulas_cannot_use_themselves(string a, string b, string c, params string[] problems)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            namespace Demo;
            [ExcelClass] public class Row
            {
                [ExcelColumn(Formula = "{{a}}")] public int A { get; set; }
                [ExcelColumn(Formula = "{{b}}")] public int B { get; set; }
                [ExcelColumn(Formula = "{{c}}")] public int C { get; set; }
            }
            """);

        Assert.Equal(
            problems,
            result.RunResult.Diagnostics
                .Where(static diagnostic => string.Equals(diagnostic.Id, "EXCELGEN023", StringComparison.Ordinal))
                .Select(static diagnostic => diagnostic.GetMessage())
                .Select(static message => $"{message[10]}: {message[(message.IndexOf("used: ", StringComparison.Ordinal) + 6)..]}"));
    }

    [Theory]
    [InlineData("[ExcelColumn(Formula = \"1\")] public System.Uri Value { get; set; } = null!;", "links cannot have a formula")]
    [InlineData("[ExcelColumn(Formula = \"1\", IsLink = false)] public System.Uri Value { get; set; } = null!;", null)]
    [InlineData("[ExcelColumn(Formula = \"1\", BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool Value { get; set; }", "cannot be combined with BooleanStyle")]
    [InlineData("[ExcelColumn(Formula = \"1\", BooleanStyle = ExcelBooleanStyle.Number)] public bool Value { get; set; }", "cannot be combined with BooleanStyle")]
    [InlineData("[ExcelColumn(Formula = \"1\", TrueText = \"Y\", FalseText = \"N\")] public bool? Value { get; set; }", "cannot be combined with BooleanStyle")]
    public void Some_values_cannot_have_a_formula(string property, string? problem)
    {
        var result = GeneratorTestHarness.Run($"using ExcelGen; namespace Demo; [ExcelClass] public class Row {{ {property} }}");

        if (problem == null)
            result.HasNoGeneratorDiagnostics();
        else
            Assert.Contains(problem, result.ErrorDiagnostic("EXCELGEN023").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(64, null)]
    [InlineData(5000, "64 levels")]
    public void Many_parentheses_do_not_crash_the_compiler(int depth, string? problem)
    {
        var formula = new string('(', depth) + "1" + new string(')', depth);
        var result = GeneratorTestHarness.Run($"using ExcelGen; namespace Demo; [ExcelClass] public class Row {{ [ExcelColumn(Formula = \"{formula}\")] public int Value {{ get; set; }} }}");

        if (problem == null)
            result.HasNoGeneratorDiagnostics();
        else
            Assert.Contains(problem, result.ErrorDiagnostic("EXCELGEN023").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(255, 1, null)]
    [InlineData(256, 1, "a text in quotes is longer than 255 characters")]
    [InlineData(250, 40, "it is longer than Excel allows")]
    public void Long_formulas_are_compiler_errors(int length, int count, string? problem)
    {
        var text = $"\\\"{new string('x', length)}\\\"";
        var formula = string.Join(" & ", Enumerable.Repeat(text, count));
        var result = GeneratorTestHarness.Run($"using ExcelGen; namespace Demo; [ExcelClass] public class Row {{ [ExcelColumn(Formula = \"{formula}\")] public string Value {{ get; set; }} = \"\"; }}");

        if (problem == null)
            result.HasNoGeneratorDiagnostics();
        else
            Assert.Contains(problem, result.ErrorDiagnostic("EXCELGEN023").GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_formulas_work_in_old_versions_of_C() =>
        GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo
            {
                public class Base { [ExcelColumn] public int Price { get; set; } }
                [ExcelClass] public class Row : Base { [ExcelColumn(Formula = "IF({Price} > 1,\r\n \"a\", \"b\")")] public string Label { get; set; } }
            }
            """, LanguageVersion.CSharp7_3).Compiles();

    private static string ReadSheet(string models, string workbook) =>
        TestExport.ReadParts(TestExport.Compile(models, workbook)())["xl/worksheets/sheet1.xml"];

    [GeneratedRegex("<f>(?<formula>[^<]*)</f>", RegexOptions.None, 1000)]
    private static partial Regex FormulaPattern();
}
