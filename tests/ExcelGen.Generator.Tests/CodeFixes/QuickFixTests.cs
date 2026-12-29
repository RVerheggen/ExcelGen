using ExcelGen.CodeFixes;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public sealed class QuickFixTests
{
    [Fact]
    public async Task Adds_columns_to_a_class()
    {
        var result = await QuickFix.ApplyAsync("EXCELGEN001", """
            using System;
            using ExcelGen;

            [ExcelClass]
            public class Person
            {
                /// <summary>The full name.</summary>
                public string Name { get; set; } = "";

                // A comment that stays.
                [Obsolete]
                public DateTime? BirthDate { get; set; }
                public int Age => 1; public bool IsActive { get; set; }

                public object Other { get; set; } = "";
                public static int Count { get; set; }
                internal int Hidden { get; set; }
                public int Field;
                public int this[int index] => index;
            }
            """);

        Assert.Equal("""
            using System;
            using ExcelGen;

            [ExcelClass]
            public class Person
            {
                /// <summary>The full name.</summary>
                [ExcelColumn]
                public string Name { get; set; } = "";

                // A comment that stays.
                [ExcelColumn]
                [Obsolete]
                public DateTime? BirthDate { get; set; }
                [ExcelColumn]
                public int Age => 1; [ExcelColumn] public bool IsActive { get; set; }

                public object Other { get; set; } = "";
                public static int Count { get; set; }
                internal int Hidden { get; set; }
                public int Field;
                public int this[int index] => index;
            }
            """, Assert.Single(result));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task Added_columns_use_the_line_breaks_of_the_file(string lineBreak)
    {
        var lines = new[] { "[ExcelGen.ExcelClass]", "public class Row", "{", "\tpublic int Value { get; set; }", "}" };

        var result = await QuickFix.ApplyAsync("EXCELGEN001", string.Join(lineBreak, lines));

        lines[3] = $"\t[global::ExcelGen.ExcelColumn]{lineBreak}\tpublic int Value {{ get; set; }}";
        Assert.Equal(string.Join(lineBreak, lines), Assert.Single(result));
    }

    [Fact]
    public async Task Adds_columns_to_records()
    {
        var result = await QuickFix.ApplyAsync("EXCELGEN001", "using ExcelGen; [ExcelClass] public record Person(string Name, [property: System.Obsolete] int Age) { public int Next => 1; }");

        Assert.Equal(
            "using ExcelGen; [ExcelClass] public record Person([property: ExcelColumn] string Name, [property: ExcelColumn] [property: System.Obsolete] int Age) { [ExcelColumn] public int Next => 1; }",
            Assert.Single(result));
    }

    [Fact]
    public async Task Adds_columns_to_all_parts_of_a_class()
    {
        var result = await QuickFix.ApplyAsync(
            "EXCELGEN001",
            "using ExcelGen; [ExcelClass] public partial class Row { public int First { get; set; } }",
            "public partial class Row { public int Second { get; set; } }");

        Assert.Equal(
            [
                "using ExcelGen; [ExcelClass] public partial class Row { [ExcelColumn] public int First { get; set; } }",
                "public partial class Row { [global::ExcelGen.ExcelColumn] public int Second { get; set; } }"
            ],
            result);
    }

    [Theory]
    [InlineData("DDEBF7", "#DDEBF7")]
    [InlineData("#fff", "#ffffff")]
    [InlineData(" #DDEBF7 ", "#DDEBF7")]
    [InlineData("Red", "#FF0000")]
    [InlineData("lightblue", "#ADD8E6")]
    [InlineData("#Orange", null)]
    [InlineData("Window", null)]
    [InlineData("Transparent", null)]
    [InlineData("#80DDEBF7", null)]
    [InlineData("rood", null)]
    [InlineData("", null)]
    public async Task Corrects_colors(string color, string? expected)
    {
        const string source = "using ExcelGen; [ExcelClass] public class Row { [ExcelColumn(TextColor = \"COLOR\", Name = \"A\")] public int Value { get; set; } }";
        var input = source.Replace("COLOR", color, StringComparison.Ordinal);

        if (expected == null)
            Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN002", input));
        else
            Assert.Equal(source.Replace("COLOR", expected, StringComparison.Ordinal), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN002", input)));
    }

    [Fact]
    public async Task Offers_every_wrong_color_once()
    {
        const string source = "using ExcelGen; [assembly: ExcelDefaults(HeaderTextColor = \"Red\")] [ExcelClass(HeaderBackgroundColor = \"blue\", HeaderTextColor = \"FFFFFF\")] [ExcelStyleWhen(nameof(Is), TextColor = \"#F00\")] public class Row { [ExcelColumn] public bool Is { get; set; } }";

        Assert.Equal(
            ["Change 'Red' to '#FF0000'", "Change 'blue' to '#0000FF'", "Change 'FFFFFF' to '#FFFFFF'", "Change '#F00' to '#FF0000'"],
            (await QuickFix.GetTitlesAsync("EXCELGEN002", source)).OrderByDescending(static title => title.Contains("Red", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("EXCELGEN005", "Order = 1", "Order = 1", "Order = 2", "Order = 1", "Order = 2", "Order = 3")]
    [InlineData("EXCELGEN008", "Order = 10", "Order = 30", "Order = 20", "Order = 1", "Order = 3", "Order = 2")]
    [InlineData("EXCELGEN008", "Order = 5", "Order = 2", "", "Order = 3", "Order = 2", "")]
    [InlineData("EXCELGEN006", "Order = 0", "Order = -5", "", "Order = 2", "Order = 1", "")]
    [InlineData("EXCELGEN006", "Order = 2147483647", "", "Order = 1", "Order = 3", "", "Order = 1")]
    [InlineData("EXCELGEN005", "Order = 3", "Order = 3", "", "Order = 2", "Order = 3", "")]
    public async Task Renumbers_columns(string id, string a, string b, string c, string newA, string newB, string newC)
    {
        static string Create(string a, string b, string c) => $$"""
            using ExcelGen;
            [ExcelClass] public class Row
            {
                [ExcelColumn({{a}})] public int A { get; set; }
                [ExcelColumn({{b}})] public int B { get; set; } // Second
                [ExcelColumn(Name = "x"{{(c.Length > 0 ? ", " : "")}}{{c}})] public int C { get; set; }
            }
            """;

        Assert.Equal(Create(newA, newB, newC), Assert.Single(await QuickFix.ApplyAsync(id, Create(a, b, c))));
    }

    [Theory]
    [InlineData("public class Base { [ExcelColumn(Order = 9)] public int A { get; set; } } [ExcelClass] public class Row : Base { [ExcelColumn(Order = 1)] public int B { get; set; } }")]
    [InlineData("[ExcelClass] public class Row { const int Last = 9; [ExcelColumn(Order = Last)] public int A { get; set; } [ExcelColumn(Order = 1)] public int B { get; set; } }")]
    public async Task Does_not_renumber_columns_that_others_can_use(string source) =>
        Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN008", "using ExcelGen; " + source));

    [Theory]
    [InlineData("EXCELGEN007", "[ExcelColumn(Format = \"0\")] public char?", "[ExcelColumn] public char?")]
    [InlineData("EXCELGEN009", "[ExcelColumn(Name = \"A\", Width = -1)] public int", "[ExcelColumn(Name = \"A\")] public int")]
    [InlineData("EXCELGEN009", "[ExcelColumn(Width = 0, Name = \"A\")] public int", "[ExcelColumn(Name = \"A\")] public int")]
    [InlineData("EXCELGEN009", "[ExcelColumn(Name = \"A\",\n  Width = 0,\n  Order = 1)] public int", "[ExcelColumn(Name = \"A\",\n  Order = 1)] public int")]
    [InlineData("EXCELGEN011", "[ExcelColumn(Name = \" \")] public int", "[ExcelColumn] public int")]
    [InlineData("EXCELGEN012", "[ExcelColumn(Format = \"\")] public int", "[ExcelColumn] public int")]
    [InlineData("EXCELGEN020", "[ExcelColumn(Total = ExcelTotal.Sum)] public string?", "[ExcelColumn] public string?")]
    [InlineData("EXCELGEN021", "[ExcelColumn(IsLink = true)] public string?", "[ExcelColumn] public string?")]
    [InlineData("EXCELGEN013", "[ExcelColumn] internal int", "[ExcelColumn] public int")]
    [InlineData("EXCELGEN013", "[ExcelColumn] int", "[ExcelColumn] public int")]
    [InlineData("EXCELGEN013", "[ExcelColumn] protected internal virtual int", "[ExcelColumn] public virtual int")]
    [InlineData("EXCELGEN013", "[ExcelColumn] required internal int", "[ExcelColumn] required public int")]
    public async Task Fixes_columns(string id, string declaration, string expected)
    {
        static string Create(string declaration) =>
            $"using ExcelGen; [ExcelClass] public class Row {{ [ExcelColumn] public int First {{ get; set; }} {declaration} Value {{ get; set; }} }}";

        Assert.Equal(Create(expected), Assert.Single(await QuickFix.ApplyAsync(id, Create(declaration))));
    }

    [Theory]
    [InlineData("EXCELGEN009", "[ExcelColumn(Name = \"A\", /* why */ Width = 0)] public int Value { get; set; }")]
    [InlineData("EXCELGEN013", "[ExcelColumn] public static int Value { get; set; }")]
    [InlineData("EXCELGEN013", "[ExcelColumn] public int Value { set { } }")]
    [InlineData("EXCELGEN013", "[ExcelColumn] internal Hidden Value { get; set; }")]
    [InlineData("EXCELGEN013", "[ExcelColumn] internal System.Collections.Generic.List<Hidden[]>? Value { get; set; }")]
    public async Task Does_not_offer_unsafe_fixes_for_columns(string id, string property) =>
        Assert.Empty(await QuickFix.GetTitlesAsync(id, $"using ExcelGen; internal enum Hidden {{ A }} [ExcelClass] public class Row {{ [ExcelColumn] public int First {{ get; set; }} {property} }}"));

    [Fact]
    public async Task Makes_a_getter_public()
    {
        var result = await QuickFix.ApplyAsync("EXCELGEN013", "using ExcelGen; [ExcelClass] public class Row { [ExcelColumn] public int Value { private get; set; } }");

        Assert.Equal("using ExcelGen; [ExcelClass] public class Row { [ExcelColumn] public int Value { get; set; } }", Assert.Single(result));
    }

    [Theory]
    [InlineData("internal sealed class Row {", "public sealed class Row {")]
    [InlineData("class Row {", "public class Row {")]
    [InlineData("sealed partial record Row {", "public sealed partial record Row {")]
    [InlineData("internal class Row { internal Hidden Other { get; set; } private void Go(Hidden value) { }", "public class Row { internal Hidden Other { get; set; } private void Go(Hidden value) { }")]
    [InlineData("internal class Row { public Row[]? Children { get; set; }", "public class Row { public Row[]? Children { get; set; }")]
    [InlineData("internal static class Row {", null)]
    [InlineData("internal class Row<T> {", null)]
    [InlineData("internal class Row : Base {", null)]
    [InlineData("internal class Row { public Hidden Other { get; set; }", null)]
    [InlineData("internal class Row { protected void Go(Hidden[] value) { }", null)]
    [InlineData("file class Row {", null)]
    public async Task Makes_classes_public(string declaration, string? expected)
    {
        static string Create(string declaration) =>
            $"using ExcelGen; internal enum Hidden {{ A }} internal class Base {{ }} [ExcelClass] {declaration} [ExcelColumn] public {(declaration.Contains("static", StringComparison.Ordinal) ? "static " : "")}int Value {{ get; set; }} }}";

        if (expected == null)
            Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN014", Create(declaration)));
        else
            Assert.Equal(Create(expected), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN014", Create(declaration))));
    }

    [Fact]
    public async Task Makes_all_parts_of_a_class_public()
    {
        var result = await QuickFix.ApplyAsync(
            "EXCELGEN014",
            "using ExcelGen; [ExcelClass] internal partial class Row { [ExcelColumn] public int A { get; set; } }",
            "internal partial class Row { }",
            "partial class Row { }");

        Assert.Equal(["using ExcelGen; [ExcelClass] public partial class Row { [ExcelColumn] public int A { get; set; } }", "public partial class Row { }", "partial class Row { }"], result);
    }

    [Theory]
    [InlineData("EXCELGEN022", "DateFormat = \"dd-MM-yyyy HH:mm\"", "(DateTimeFormat = \"dd-MM-yyyy HH:mm\")")]
    [InlineData("EXCELGEN010", "FontSize = 0", "")]
    [InlineData("EXCELGEN012", "DecimalFormat = \"\"", "")]
    public async Task Fixes_settings_of_classes_and_projects(string id, string setting, string expected)
    {
        const string model = " public class Row { [ExcelColumn] public System.DateTime Value { get; set; } }";

        Assert.Equal($"using ExcelGen; [ExcelClass{expected}]{model}", Assert.Single(await QuickFix.ApplyAsync(id, $"using ExcelGen; [ExcelClass({setting})]{model}")));
        Assert.Equal(
            $"using ExcelGen; [assembly: ExcelDefaults{expected}] [ExcelClass]{model}",
            Assert.Single(await QuickFix.ApplyAsync(id, $"using ExcelGen; [assembly: ExcelDefaults({setting})] [ExcelClass]{model}")));
    }

    [Fact]
    public async Task Does_not_replace_an_existing_DateTimeFormat() =>
        Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN022", "using ExcelGen; [ExcelClass(DateFormat = \"HH:mm\", DateTimeFormat = \"HH\")] public class Row { [ExcelColumn] public int Value { get; set; } }"));

    [Theory]
    [InlineData("\"{Prise} * {Quantity}\"", "\"{Price} * {Quantity}\"")]
    [InlineData("\"{price} * {QUANTITY}\"", "\"{Price} * {Quantity}\"")]
    [InlineData("\"{Unit price} * 2\"", "\"{Price} * 2\"")]
    [InlineData("\"{Pirce} * 2\"", "\"{Price} * 2\"")]
    [InlineData("\"ROUND({Price}; 2)\"", "\"ROUND({Price}, 2)\"")]
    [InlineData("\"IF({Price} > 1; \\\"a;b\\\"; \\\"{Prise}\\\")\"", "\"IF({Price} > 1, \\\"a;b\\\", \\\"{Prise}\\\")\"")]
    [InlineData("@\"IF({Price} > 1; \"\"a\"\"; 2)\"", "@\"IF({Price} > 1, \"\"a\"\", 2)\"")]
    [InlineData("\"\"\"IF({Price} > 1; \"a\"; 2)\"\"\"", "\"\"\"IF({Price} > 1, \"a\", 2)\"\"\"")]
    [InlineData("\"SUM({1,2;3,4}; {Prise})\"", "\"SUM({1,2;3,4}, {Price})\"")]
    [InlineData("\"{Something} * 2\"", null)]
    [InlineData("\"{Amoun} * 2\"", null)] // Only the column itself looks like it.
    [InlineData("\"{Other} * 2\"", null)] // Exists, but is not a column.
    [InlineData("\"{Cost}\"", null)] // Cost1 and Cost2 are equally likely.
    [InlineData("\"({Price}\"", null)]
    [InlineData("\"{Price} * 1,5\"", null)]
    [InlineData("\"{Price\"", null)]
    [InlineData("Shared", null)]
    public async Task Corrects_formulas(string formula, string? expected)
    {
        static string Create(string formula) => $$"""
            using ExcelGen;
            [ExcelClass] public class Row
            {
                private const string Shared = "{Prise}";
                [ExcelColumn(Name = "Unit price")] public decimal Price { get; set; }
                [ExcelColumn] public int Quantity { get; set; }
                [ExcelColumn] public int Cost1 { get; set; }
                [ExcelColumn] public int Cost2 { get; set; }
                public int Other { get; set; }
                [ExcelColumn(Formula = {{formula}})] public decimal Amount { get; set; }
            }
            """;

        if (expected == null)
            Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN023", Create(formula)));
        else
            Assert.Equal(Create(expected), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN023", Create(formula))));
    }

    [Theory]
    [InlineData("Nam", "Name")]
    [InlineData("name", "Name")]
    [InlineData("Adress.City", "Address.City")]
    [InlineData("Address?.City", "Address.City")]
    [InlineData("Customer.Address.Ctiy", "Address.City")]
    [InlineData("Customer", null)]
    [InlineData("Address.Zip", null)]
    [InlineData("", null)]
    public async Task Corrects_paths(string path, string? expected)
    {
        static string Create(string path) => $$"""
            using ExcelGen;
            public interface IPlace { string City { get; } }
            public interface IAddress : IPlace { }
            public class Customer { public string Name { get; set; } = ""; public IAddress? Address { get; set; } }
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "Name.Length")]
                [ExcelColumn(Path = "{{path}}", Name = "A")]
                public Customer? Customer { get; set; }
            }
            """;

        if (expected == null)
            Assert.Empty(await QuickFix.GetTitlesAsync("EXCELGEN024", Create(path)));
        else
            Assert.Equal(Create(expected), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN024", Create(path))));
    }

    [Fact]
    public async Task Fixes_the_right_column_of_a_property()
    {
        static string Create(string settings, string formula) => $$"""
            using ExcelGen;
            public class Data { public int A { get; set; } public int B { get; set; } }
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "A", Width = 10)] [ExcelColumn(Path = "B"{{settings}})] public Data? Data { get; set; }
                [ExcelColumn(Formula = "{{formula}}")] public int Sum { get; set; }
            }
            """;

        Assert.Equal(["Remove Width"], await QuickFix.GetTitlesAsync("EXCELGEN009", Create(", Width = 0", "1")));
        Assert.Equal(Create("", "1"), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN009", Create(", Width = 0", "1"))));
        Assert.Equal(Create("", "{DataA} + 1"), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN023", Create("", "{Data.A} + 1"))));
        Assert.Equal(Create(", Order = 1", "1"), Assert.Single(await QuickFix.ApplyAsync("EXCELGEN006", Create(", Order = 0", "1"))));
    }

    [Fact]
    public async Task Fixes_a_whole_project_at_once()
    {
        const string first = "using ExcelGen; [ExcelClass] public class A { [ExcelColumn(Width = 0)] public int X { get; set; } [ExcelColumn(Width = -1, Name = \"y\")] public int Y { get; set; } }";
        const string second = "using ExcelGen; [ExcelClass] public class B { [ExcelColumn(Width = 0)] public int X { get; set; } }";

        Assert.Equal(
            [
                "using ExcelGen; [ExcelClass] public class A { [ExcelColumn] public int X { get; set; } [ExcelColumn(Name = \"y\")] public int Y { get; set; } }",
                "using ExcelGen; [ExcelClass] public class B { [ExcelColumn] public int X { get; set; } }"
            ],
            await QuickFix.ApplyToAllAsync("EXCELGEN009", first, second));
        Assert.Equal(
            ["using ExcelGen; [ExcelClass] public class A { [ExcelColumn] public int X { get; set; } }", "using ExcelGen; [ExcelClass] public class B { [ExcelColumn] public int X { get; set; } }"],
            await QuickFix.ApplyToAllAsync("EXCELGEN001", first.Replace("[ExcelColumn(Width = 0)] ", "", StringComparison.Ordinal).Replace(" [ExcelColumn(Width = -1, Name = \"y\")] public int Y { get; set; }", "", StringComparison.Ordinal), second.Replace("[ExcelColumn(Width = 0)] ", "", StringComparison.Ordinal)));
    }

    [Fact]
    public void Fixes_belong_to_messages_that_exist()
    {
        var ids = typeof(ExcelGenGenerator).Assembly.GetType("ExcelGen.Generator.Diagnostics.ExcelGenDiagnostics", throwOnError: true)!.GetFields()
            .Select(static field => field.GetValue(null))
            .OfType<DiagnosticDescriptor>()
            .Select(static descriptor => descriptor.Id)
            .ToArray();

        Assert.NotEmpty(ids);
        Assert.All(new ExcelGenCodeFixProvider().FixableDiagnosticIds, id => Assert.Contains(id, ids));
    }
}
