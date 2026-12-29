using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

public sealed class PathTests
{
    private const string Order = """
        public class Address { public string? City { get; set; } }
        public class Customer { public string Name { get; set; } = ""; public Address? Address { get; set; } public int Points { get; set; } }
        [ExcelClass] public class Order
        {
            [ExcelColumn] public int Number { get; set; }
            [ExcelColumn(Path = "Name", Name = "Customer")]
            [ExcelColumn(Path = "Address.City")]
            [ExcelColumn(Path = "Points", Total = ExcelTotal.Sum)]
            public Customer? Customer { get; set; }
        }
        """;

    private const string Orders = """
        new[]
        {
            new Order { Number = 1, Customer = new Customer { Name = "Ann", Address = new Address { City = "Paris" }, Points = 5 } },
            new Order { Number = 2, Customer = new Customer { Name = "Bob" } },
            new Order { Number = 3 }
        }
        """;

    // The properties of the object.
    private static readonly (string Type, string Name, string Value, string Settings)[] Values =
    [
        ("string", "Text", "\" x \"", "BackgroundColor = \"#DDEBF7\""),
        ("char", "Char", "'c'", ""),
        ("bool", "Bool", "true", ""),
        ("bool", "Check", "true", "BooleanStyle = ExcelBooleanStyle.Checkbox"),
        ("bool", "Number", "true", "BooleanStyle = ExcelBooleanStyle.Number, Total = ExcelTotal.Sum"),
        ("bool", "Words", "true", "TrueText = \"Yes\", FalseText = \"\""),
        ("int", "Int", "7", "Format = \"0.0\""),
        ("ulong", "Unsigned", "ulong.MaxValue", "Total = ExcelTotal.Max"),
        ("decimal", "Decimal", "1.50m", ""),
        ("double", "Double", "0.1", "TextColor = \"#FF0000\""),
        ("DateTime", "Date", "new DateTime(2026, 12, 29)", ""),
        ("DateTime", "DateTime", "new DateTime(2026, 12, 29, 1, 2, 3)", "Format = \"HH:mm\""),
        ("DateTimeOffset", "Offset", "new DateTimeOffset(2026, 12, 29, 1, 2, 3, TimeSpan.FromHours(2))", ""),
        ("DateOnly", "Day", "new DateOnly(2026, 12, 29)", ""),
        ("TimeOnly", "Time", "new TimeOnly(1, 2, 3)", ""),
        ("TimeSpan", "Span", "TimeSpan.FromHours(30)", "Total = ExcelTotal.Sum"),
        ("Size", "Size", "Demo.Size.Large", ""),
        ("Guid", "Guid", "new Guid(\"6f9619ff-8b86-d011-b42d-00c04fc964ff\")", ""),
        ("Uri", "Link", "new Uri(\"https://example.com/a?b=1\")", ""),
        ("Uri", "Address", "new Uri(\"https://example.com/a?b=1\")", "IsLink = false")
    ];

    [Fact]
    public void Shows_values_of_other_objects()
    {
        var sheet = ReadSheet(Order, Orders + ".ToExcel()");

        Assert.Contains("<v>Number</v></c><c s=\"1\" t=\"str\"><v>Customer</v></c><c s=\"1\" t=\"str\"><v>CustomerAddressCity</v></c><c s=\"1\" t=\"str\"><v>CustomerPoints</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<row r=\"2\"><c><v>1</v></c><c t=\"str\"><v>Ann</v></c><c t=\"str\"><v>Paris</v></c><c><v>5</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<row r=\"3\"><c><v>2</v></c><c t=\"str\"><v>Bob</v></c><c/><c><v>0</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<row r=\"4\"><c><v>3</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<f>SUBTOTAL(109,D2:D4)</f><v>5</v>", sheet, StringComparison.Ordinal);
    }

    /// <summary>Every kind of value and object gives the same file as a class that reads the values itself.</summary>
    [Theory]
    [InlineData("class", "", "", "?.")]
    [InlineData("class", "", "?", "?.")]
    [InlineData("class", "?", "", "?.")]
    [InlineData("struct", "", "", ".")]
    [InlineData("struct", "", "?", "?.")]
    [InlineData("struct", "?", "?", "?.")]
    [InlineData("record struct", "?", "", ".")]
    public void Every_type_gives_the_same_file_as_a_property_of_the_class(string kind, string nullableValue, string nullableObject, string access)
    {
        var models = $$"""
            public enum Size { Small, [System.ComponentModel.DataAnnotations.Display(Name = "Very large")] Large }
            public {{kind}} Data
            {
                public Data(int number) { {{string.Join(' ', Values.Select(value => $"{value.Name} = number == 1 ? default : {value.Value};"))}} }
                {{string.Join('\n', Values.Select(value => $"public {value.Type}{(value.Type is "Uri" or "string" ? "?" : nullableValue)} {value.Name} {{ get; }}"))}}
            }
            public abstract class Base
            {
                public int Number { get; set; }
                public bool IsOdd => Number % 2 == 1;
                public Data{{nullableObject}} Data => Number == 2 ? default{{(kind == "class" && nullableObject.Length == 0 ? "!" : "")}} : new Data(Number);
            }
            [ExcelClass(AutoSizeColumns = true)] [ExcelStyleWhen(nameof(IsOdd), Bold = true)] public class Nested : Base
            {
                {{string.Concat(Values.Select(value => $"[ExcelColumn(Path = \"{value.Name}\", Name = \"{value.Name}\"{Join(value.Settings)})]\n"))}}
                [ExcelStyleWhen(nameof(IsOdd), TextColor = "#808080")]
                public Data{{nullableObject}} Values => Data;
            }
            [ExcelClass(AutoSizeColumns = true)] [ExcelStyleWhen(nameof(IsOdd), Bold = true)] public class Flat : Base
            {
                {{string.Join('\n', Values.Select(value => $"[ExcelColumn(Name = \"{value.Name}\"{Join(value.Settings)}), ExcelStyleWhen(nameof(IsOdd), TextColor = \"#808080\")] public {value.Type}{(value.Type is "Uri" or "string" || access == "?." ? "?" : nullableValue)} X{value.Name} => Data{access}{value.Name};"))}}
            }
            """;

        var nested = TestExport.ReadParts(TestExport.Compile(models, Create("Nested"))());
        var flat = TestExport.ReadParts(TestExport.Compile(models, Create("Flat"))());

        Assert.Equal(flat, nested);
        Assert.Contains("Very large", nested["xl/worksheets/sheet1.xml"], StringComparison.Ordinal);

        static string Join(string settings) => settings.Length > 0 ? ", " + settings : "";
        static string Create(string type) => $"Create(workbook => workbook.AddSheet(\"Rows\", new[] {{ new {type} {{ Number = 0 }}, new {type} {{ Number = 1 }}, new {type} {{ Number = 2 }}, new {type} {{ Number = 3 }} }}))";
    }

    [Fact]
    public void Columns_of_a_path_can_be_chosen()
    {
        var sheet = ReadSheet(Order, Orders + ".ToExcel(columns => { columns.CustomerName.Remove(); columns.CustomerAddressCity.Header = \"City\"; columns.CustomerPoints.IsHidden = true; })");

        Assert.Contains("<v>Number</v></c><c s=\"1\" t=\"str\"><v>City</v></c><c s=\"1\" t=\"str\"><v>CustomerPoints</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("<row r=\"2\"><c><v>1</v></c><c t=\"str\"><v>Paris</v></c><c><v>5</v></c></row>", sheet, StringComparison.Ordinal);
        Assert.Contains("hidden=\"1\"", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void Objects_are_read_once_per_row_and_not_for_removed_columns()
    {
        const string models = """
            public class Customer { public string Name => "Ann"; public string City => "Paris"; }
            [ExcelClass] public class Row
            {
                public static int Reads;
                [ExcelColumn] public int Number => Reads;
                [ExcelColumn(Path = "Name")] [ExcelColumn(Path = "City")] public Customer Customer { get { Reads++; return new Customer(); } }
            }
            """;

        // Number is written after the object is read.
        var all = ReadSheet(models, "Create<Row>().ToExcel()");
        var one = ReadSheet(models, "Create<Row>().ToExcel(columns => columns.CustomerName.Remove())");
        var none = ReadSheet(models, "Create<Row>().ToExcel(columns => { columns.CustomerName.Remove(); columns.CustomerCity.Remove(); })");

        Assert.Contains("<row r=\"3\"><c><v>2</v></c><c t=\"str\"><v>Ann</v></c><c t=\"str\"><v>Paris</v></c></row>", all, StringComparison.Ordinal);
        Assert.Contains("<row r=\"3\"><c><v>2</v></c><c t=\"str\"><v>Paris</v></c></row>", one, StringComparison.Ordinal);
        Assert.Contains("<row r=\"3\"><c><v>0</v></c></row>", none, StringComparison.Ordinal);
    }

    [Fact]
    public void Formulas_can_use_and_be_used_by_paths()
    {
        const string models = """
            public class Product { public decimal Price => 2.5m; public decimal Double => 5m; }
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "Price")] [ExcelColumn(Path = "Double", Formula = "{ProductPrice} * 2")] public Product Product { get; } = new Product();
                [ExcelColumn(Formula = "SUM({ProductPrice}:{ProductDouble})")] public decimal Sum => 7.5m;
            }
            """;

        var sheet = ReadSheet(models, "Create<Row>().ToExcel()");

        Assert.Contains("<row r=\"2\"><c><v>2.5</v></c><c><f>A2 * 2</f><v>5</v></c><c><f>SUM(A2:B2)</f><v>7.5</v></c></row>", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void Order_applies_to_each_column()
    {
        const string models = """
            public class Data { public int A => 1; public int B => 2; public int C => 3; }
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "A", Order = 4)] [ExcelColumn(Path = "B")] [ExcelColumn(Path = "C", Order = 1)] public Data Data { get; } = new Data();
                [ExcelColumn] public int D => 4;
            }
            """;

        Assert.Contains("<row r=\"2\"><c><v>3</v></c><c><v>2</v></c><c><v>4</v></c><c><v>1</v></c></row>", ReadSheet(models, "Create<Row>().ToExcel()"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public interface INamed { string Name { get; } } public interface IData : INamed { } public class Data : IData { public string Name => \"found\"; }", "IData", "Name")]
    [InlineData("public class Base { public virtual string Name => \"\"; } public class Data : Base { public override string Name => \"found\"; }", "Data", "Name")]
    [InlineData("public class Base { public string Name => \"found\"; } public class Data : Base { private new int Name => 1; }", "Data", "Name")]
    [InlineData("public class Base { public int Name => 1; } public class Data : Base { public new string Name => \"found\"; }", "Data", "Name")]
    [InlineData("public record Data { public string @class => \"found\"; }", "Data", "class")]
    [InlineData("public class Data { public Data Next => this; public string Name => \"found\"; }", "Data", "Next.Next.Name")]
    [InlineData("public class Data<T> { public T? Value { get; set; } } public class Text : Data<string> { public Text() { Value = \"found\"; } }", "Data<string>", "Value", "Text")]
    public void Finds_properties_like_the_compiler(string types, string type, string path, string created = "Data")
    {
        var models = $$"""
            {{types}}
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "{{path}}", Name = "A")] public {{type}} @event { get; } = new {{created}}();
            }
            """;

        Assert.Contains("<row r=\"2\"><c t=\"str\"><v>found</v></c></row>", ReadSheet(models, "Create<Row>().ToExcel()"), StringComparison.Ordinal);
    }

    [Fact]
    public void Parts_of_simple_values_can_be_shown()
    {
        const string models = """
            [ExcelClass] public class Row
            {
                [ExcelColumn] [ExcelColumn(Path = "Year")] [ExcelColumn(Path = "Date.Month")] public DateTime? Day => new DateTime(2026, 12, 29);
                [ExcelColumn(Path = "Length")] public string? Text => null;
                [ExcelColumn(Path = "Length")] public int[] Numbers => new int[3];
            }
            """;

        var sheet = ReadSheet(models, "Create<Row>().ToExcel()");

        Assert.Contains("<v>DayDateMonth</v>", sheet, StringComparison.Ordinal);
        Assert.Matches("<row r=\"2\"><c( s=\"[0-9]+\")?><v>46385</v></c><c><v>2026</v></c><c><v>12</v></c><c/><c><v>3</v></c></row>", sheet);
    }

    [Fact]
    public void Records_and_inherited_properties_can_have_paths()
    {
        const string models = """
            public record Customer(string Name, int Age);
            public abstract class Base { [ExcelColumn(Path = "Name")] [ExcelColumn(Path = "Age")] public virtual Customer? Customer => null; }
            [ExcelClass] public class Row : Base { public override Customer? Customer => new("Ann", 30); }
            [ExcelClass] public record Line([property: ExcelColumn(Path = "Name")] Customer Buyer);
            """;

        Assert.Contains("<row r=\"2\"><c t=\"str\"><v>Ann</v></c><c><v>30</v></c></row>", ReadSheet(models, "Create<Row>().ToExcel()"), StringComparison.Ordinal);
        Assert.Contains("<row r=\"2\"><c t=\"str\"><v>Bob</v></c></row>", ReadSheet(models, "new[] { new Line(new Customer(\"Bob\", 1)) }.ToExcel()"), StringComparison.Ordinal);
    }

    [Fact]
    public void Asynchronous_rows_give_the_same_file()
    {
        Assert.SkipUnless(TestExport.SupportsAsync, "Only the .NET 8 build reads rows asynchronously.");

        Assert.Equal(
            TestExport.ReadParts(TestExport.Compile(Order, Orders + ".ToExcel()")()),
            TestExport.ReadParts(TestExport.Compile(Order, $"ReadAsync({Orders}).ToExcel()")()));
        Assert.Equal(
            TestExport.ReadParts(TestExport.Compile(Order, Orders + ".ToExcel(columns => columns.CustomerName.Remove())")()),
            TestExport.ReadParts(TestExport.Compile(Order, $"ReadAsync({Orders}).ToExcel(columns => columns.CustomerName.Remove())")()));
    }

    [Fact]
    public void Generated_paths_work_in_old_and_new_versions()
    {
        const string source = """
            using System; using ExcelGen;
            public struct Point { public int X { get; set; } public DateTimeOffset Date { get; set; } }
            public class Data { public Point? Point { get; set; } public Point Other { get; set; } public bool Is { get; set; } public ulong Big { get; set; } public DateTimeOffset? Last { get; set; } public object Object { get; set; } }
            [ExcelClass] public class Row
            {
                [ExcelColumn(Path = "Point.X")] [ExcelColumn(Path = "Point.Date")] [ExcelColumn(Path = "Other.Date")] [ExcelColumn(Path = "Last")] [ExcelColumn(Path = "Big")]
                [ExcelColumn(Path = "Is", TrueText = "a", FalseText = "")] public Data Data { get; set; }
                [ExcelColumn(Path = "X")] [ExcelColumn(Path = "Date")] public Point Point { get; set; }
            }
            """;

        var result = GeneratorTestHarness.Run(source, LanguageVersion.CSharp7_3);
        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        GeneratorTestHarness.Run("#nullable disable\n" + source).Compiles();
    }

    private static string ReadSheet(string models, string workbook) =>
        TestExport.ReadParts(TestExport.Compile(models, workbook)())["xl/worksheets/sheet1.xml"];
}
