using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class FormattingDiagnosticTests
{
    [Fact]
    public void Reports_an_invalid_header_background_color()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass(HeaderBackgroundColor = "blue")] public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN002");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
    }

    [Theory]
    [InlineData("[ExcelClass(HeaderTextColor = \"white\")]", "[ExcelColumn]", "'white' on 'Person'")]
    [InlineData("[ExcelClass]", "[ExcelColumn(TextColor = \"#12345\")]", "'#12345' on 'Person.Name'")]
    [InlineData("[ExcelClass]", "[ExcelColumn(BackgroundColor = \"\")]", "'' on 'Person.Name'")]
    public void Reports_other_invalid_colors(string classAttribute, string columnAttribute, string message)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            {{classAttribute}} public class Person { {{columnAttribute}} public string Name { get; set; } = ""; }
            """);

        var diagnostic = result.ErrorDiagnostic("EXCELGEN002");
        Assert.Contains(message, diagnostic.GetMessage(), StringComparison.Ordinal);
        result.Compiles();
    }

    [Fact]
    public void Reports_unsupported_property_type()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            [ExcelClass] public class Person { [ExcelColumn] public Version? Id { get; set; } }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN003");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("Version", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Allows_supported_primitive_enum_and_nullable_property_types()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            enum Status { Unknown, Active }
            [ExcelClass] public class Person
            {
                [ExcelColumn] public int Id { get; set; }
                [ExcelColumn] public decimal? Salary { get; set; }
                [ExcelColumn] public DateTime? BirthDate { get; set; }
                [ExcelColumn] public TimeSpan Duration { get; set; }
                [ExcelColumn] public TimeSpan? Break { get; set; }
                [ExcelColumn] public DateOnly Start { get; set; }
                [ExcelColumn] public TimeOnly? Alarm { get; set; }
                [ExcelColumn] public DateTimeOffset? Changed { get; set; }
                [ExcelColumn] public Status Status { get; set; }
            }
            """);

        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN003");
    }

    [Theory]
    [InlineData("bool?", "Flag")]
    [InlineData("Status?", "Status")]
    public void Reports_unsupported_nullable_formatting(string propertyType, string propertyName)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            public enum Status { Unknown, Active }
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "0")] public {{propertyType}} {{propertyName}} { get; set; }
            }
            """);

        result.ErrorDiagnostic("EXCELGEN007");
        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN003");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Fact]
    public void Allows_nullable_numeric_date_and_time_formatting()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "0.00")] public decimal? Salary { get; set; }
                [ExcelColumn(Format = "yyyy-MM-dd")] public DateTime? BirthDate { get; set; }
                [ExcelColumn(Format = "[h]:mm")] public TimeSpan? Duration { get; set; }
                [ExcelColumn(Format = "MMM yyyy")] public DateOnly? Start { get; set; }
                [ExcelColumn(Format = "h:mm AM/PM")] public TimeOnly? Alarm { get; set; }
                [ExcelColumn(Format = "yyyy-MM-dd")] public DateTimeOffset? Changed { get; set; }
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Theory]
    [InlineData("TimeSpan")]
    [InlineData("DateOnly")]
    [InlineData("TimeOnly")]
    [InlineData("DateTimeOffset")]
    [InlineData("Uri")]
    [InlineData("Guid")]
    public void Only_the_types_of_the_system_are_supported(string typeName)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            namespace Demo;
            public struct {{typeName}} { }
            [ExcelClass] public class Person { [ExcelColumn] public {{typeName}} Value { get; set; } }
            """);

        result.SingleDiagnostic("EXCELGEN003");
    }

    [Fact]
    public void Does_not_duplicate_unsupported_type_diagnostic_for_nullable_formatting()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "D")] public Half? Id { get; set; }
            }
            """);

        result.SingleDiagnostic("EXCELGEN003");
        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN007");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Reports_non_positive_explicit_font_size(double fontSize)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass(FontSize = {{fontSize}})] public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN010");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Theory]
    [InlineData("HorizontalAlignment = (ExcelHorizontalAlignment)8", "HorizontalAlignment", "8")]
    [InlineData("VerticalAlignment = (ExcelVerticalAlignment)5", "VerticalAlignment", "5")]
    public void Reports_invalid_column_formatting_values(
        string configuration,
        string propertyName,
        string value)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass] public class Person
            {
                [ExcelColumn({{configuration}})] public string Name { get; set; } = "";
            }
            """);

        var diagnostic = result.ErrorDiagnostic("EXCELGEN016");
        Assert.Contains(propertyName, diagnostic.GetMessage(), StringComparison.Ordinal);
        Assert.Contains(value, diagnostic.GetMessage(), StringComparison.Ordinal);
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.DoesNotEmitSource("ExcelGen_Dispatcher.g.cs");
        Assert.Null(result.RunResult.Results.Single().Exception);
        result.Compiles();
    }

    [Fact]
    public void Generates_valid_types_when_another_type_has_invalid_formatting()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass] public class InvalidPerson
            {
                [ExcelColumn(HorizontalAlignment = (ExcelHorizontalAlignment)99)]
                public string Name { get; set; } = "";
            }

            [ExcelClass] public class ValidPerson
            {
                [ExcelColumn(WrapText = true)]
                public string Name { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN016");
        result.DoesNotEmitSource("InvalidPerson_ExcelMapper.g.cs");
        result.EmitsSource("ValidPerson_ExcelMapper.g.cs");
        result.EmitsSource("ExcelGen_Dispatcher.g.cs");
        Assert.DoesNotContain(
            "InvalidPerson",
            result.GeneratedSource("ExcelGen_Dispatcher.g.cs"),
            StringComparison.Ordinal);
        result.Compiles();
    }

    [Theory]
    [InlineData(409, false)]
    [InlineData(409.5, true)]
    public void Reports_font_sizes_excel_cannot_open(double size, bool isReported)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass(FontSize = {{size.ToString(System.Globalization.CultureInfo.InvariantCulture)}})]
            public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            """);

        Assert.Equal(isReported, result.GeneratorDiagnostics.Any(static diagnostic => diagnostic.Id == "EXCELGEN010"));
    }

    [Theory]
    [InlineData("0.00 \"abc", true)]
    [InlineData("0[Red", true)]
    [InlineData("0\\", true)]
    [InlineData("0_", true)]
    [InlineData("0*", true)]
    [InlineData("0.00 \"[\"", false)]
    [InlineData("0\\\"", false)]
    [InlineData("[Red]#,##0.00_);(#,##0.00)", false)]
    [InlineData("[$\u20AC-413] #,##0.00", false)]
    [InlineData("* 0", false)]
    public void Reports_number_formats_excel_cannot_open(string format, bool isReported)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = {{Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(format, quote: true)}})]
                public int Age { get; set; }
            }
            """);

        if (isReported)
            result.ErrorDiagnostic("EXCELGEN017");
        else
            result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Theory]
    [InlineData("string", "BooleanStyle = ExcelBooleanStyle.Checkbox", "only work on bool")]
    [InlineData("int?", "TrueText = \"Yes\", FalseText = \"No\"", "only work on bool")]
    [InlineData("bool", "TrueText = \"Yes\"", "must both be set")]
    [InlineData("bool?", "FalseText = \"No\"", "must both be set")]
    [InlineData("bool", "BooleanStyle = ExcelBooleanStyle.Number, TrueText = \"Yes\", FalseText = \"No\"", "cannot be combined")]
    public void Reports_boolean_settings_that_cannot_work(string propertyType, string settings, string reason)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn({{settings}})] public {{propertyType}} Value { get; set; } }
            """);

        var diagnostic = result.ErrorDiagnostic("EXCELGEN018");
        Assert.Contains(reason, diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Reports_an_unknown_boolean_style()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn(BooleanStyle = (ExcelBooleanStyle)9)] public bool Value { get; set; } }
            """);

        result.ErrorDiagnostic("EXCELGEN016");
    }

    [Theory]
    [InlineData("bool", "TrueText = \"\", FalseText = \"\"")]
    [InlineData("bool?", "TrueText = \"\", FalseText = \"\"")]
    [InlineData("bool?", "BooleanStyle = ExcelBooleanStyle.TrueFalse, TrueText = \"Yes\", FalseText = \"No\"")]
    public void Boolean_settings_give_code_that_compiles(string propertyType, string settings)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn({{settings}})] public {{propertyType}} Value { get; set; } }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Theory]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"Missing\", Bold = true)]", "no property with that name")]
    [InlineData("[ExcelStyleWhen(\"Missing\", Bold = true)]", "[ExcelColumn]", "'Missing' on 'Row'")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"Name\", Bold = true)]", "must be a public bool")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"IsMaybe\", Bold = true)]", "must be a public bool")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"IsHidden\", Bold = true)]", "must be a public bool")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"IsStatic\", Bold = true)]", "must be a public bool")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(\"IsSet\")]", "sets no TextColor")]
    [InlineData("", "[ExcelColumn, ExcelStyleWhen(null!, Bold = true)]", "no property with that name")]
    public void Reports_conditional_styles_that_cannot_work(string classAttribute, string columnAttributes, string message)
    {
        var result = RunConditionalStyle(classAttribute, columnAttributes, string.Empty);

        Assert.Contains(message, result.ErrorDiagnostic("EXCELGEN019").GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Reports_a_conditional_style_on_a_property_that_is_not_a_column()
    {
        var result = RunConditionalStyle(string.Empty, "[ExcelColumn]", "[ExcelStyleWhen(\"IsSet\", Bold = true)]");

        Assert.Contains("no [ExcelColumn]", result.ErrorDiagnostic("EXCELGEN019").GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Reports_an_invalid_color_in_a_conditional_style()
    {
        var result = RunConditionalStyle(string.Empty, "[ExcelColumn, ExcelStyleWhen(\"IsSet\", TextColor = \"red\")]", string.Empty);

        Assert.Contains("'red' on 'Row.Name'", result.ErrorDiagnostic("EXCELGEN002").GetMessage(), StringComparison.Ordinal);
        result.Compiles();
    }

    private static GeneratorTestContext RunConditionalStyle(string classAttribute, string columnAttributes, string otherAttributes) =>
        GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass]{{classAttribute}} public class Row
            {
                {{columnAttributes}} public string Name { get; set; } = "";
                {{otherAttributes}} public string Other { get; set; } = "";
                public bool IsSet { get; set; }
                public bool? IsMaybe { get; set; }
                internal bool IsHidden { get; set; }
                public static bool IsStatic { get; set; }
            }
            """);

    [Theory]
    [InlineData("string", "Sum", "only works on numbers and TimeSpan")]
    [InlineData("DateTime", "Average", "only works on numbers and TimeSpan")]
    [InlineData("DayOfWeek", "Max", "only works on numbers, dates and times")]
    [InlineData("bool?", "Sum", "BooleanStyle")]
    [InlineData("int", "Sum + 40", "does not exist")]
    public void Reports_totals_that_do_not_work_for_the_type(string type, string total, string message)
    {
        var result = RunTotal(type, total);

        Assert.Contains(message, result.ErrorDiagnostic("EXCELGEN020").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("string?", "Count")]
    [InlineData("bool", "Count")]
    [InlineData("decimal?", "Average")]
    [InlineData("TimeSpan?", "Sum")]
    [InlineData("DateOnly?", "Min")]
    [InlineData("TimeOnly", "Max")]
    [InlineData("DateTimeOffset", "Max")]
    public void Accepts_totals_that_work_for_the_type(string type, string total) => RunTotal(type, total).Compiles();

    private static GeneratorTestContext RunTotal(string type, string total) =>
        GeneratorTestHarness.Run($$"""
            using System;
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn(Total = ExcelTotal.{{total}})] public {{type}} Value { get; set; } = default!; }
            """);

    [Theory]
    [InlineData("int", "true")]
    [InlineData("string?", "false")]
    public void Reports_a_link_setting_on_other_types(string type, string value)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn(IsLink = {{value}})] public {{type}} Value { get; set; } }
            """);

        Assert.Contains("only works on Uri", result.ErrorDiagnostic("EXCELGEN021").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("HeaderTextColor = \"white\"", "EXCELGEN002")]
    [InlineData("HeaderBackgroundColor = \"\"", "EXCELGEN002")]
    [InlineData("FontSize = 0", "EXCELGEN010")]
    [InlineData("DateFormat = \"yyyy\\\"\"", "EXCELGEN017")]
    [InlineData("DateTimeFormat = \"[h:mm\"", "EXCELGEN017")]
    [InlineData("DecimalFormat = \"0.00_\"", "EXCELGEN017")]
    public void Reports_mistakes_in_project_defaults_once(string setting, string id)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [assembly: ExcelDefaults({{setting}})]
            [ExcelClass] public class A { [ExcelColumn] public int Value { get; set; } }
            [ExcelClass] public class B { [ExcelColumn] public int Value { get; set; } }
            """);

        var diagnostic = result.ErrorDiagnostic(id);
        Assert.Contains("'ExcelDefaults'", diagnostic.GetMessage(), StringComparison.Ordinal);
        Assert.Equal(1, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
        result.Compiles();
    }

    [Theory]
    [InlineData("DateFormat")]
    [InlineData("DateTimeFormat")]
    [InlineData("DecimalFormat")]
    public void Reports_mistakes_in_the_default_formats_of_a_class(string setting)
    {
        var invalid = Run("0\\\"");
        var empty = Run(" ");

        var diagnostic = invalid.ErrorDiagnostic("EXCELGEN017");
        Assert.Contains($"'{setting}' on 'Row'", diagnostic.GetMessage(), StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Warning, empty.SingleDiagnostic("EXCELGEN012").Severity);
        empty.Compiles();

        GeneratorTestContext Run(string format) => GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass({{setting}} = "{{format}}")] public class Row { [ExcelColumn] public System.DateTime Value { get; set; } }
            """);
    }

    [Theory]
    [InlineData("dd-MM-yyyy HH:mm", true)]
    [InlineData("dd-MM-yyyy mm:ss", true)]
    [InlineData("[h]", true)]
    [InlineData("dd-MM-yyyy", false)]
    [InlineData("d mmmm yyyy", false)]
    [InlineData("[White][$-409]dd' 'MM' 'yyyy", false)]
    [InlineData("dd \\\"this\\\" \\\\h yyyy", false)]
    public void Warns_when_the_date_format_shows_a_time(string format, bool isReported)
    {
        var defaults = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [assembly: ExcelDefaults(DateFormat = "{{format}}")]
            [ExcelClass] public class A { [ExcelColumn] public System.DateTime Value { get; set; } }
            [ExcelClass] public class B { [ExcelColumn] public System.DateTime Value { get; set; } }
            """);
        var model = GeneratorTestHarness.Run($$"""
            using ExcelGen;
            [ExcelClass(DateFormat = "{{format}}", DateTimeFormat = "dd-MM-yyyy HH:mm")]
            public class Row { [ExcelColumn(Format = "HH:mm")] public System.DateTime Value { get; set; } }
            """);

        foreach (var (result, owner) in new[] { (defaults, "ExcelDefaults"), (model, "Row") })
        {
            if (isReported)
            {
                var diagnostic = result.SingleDiagnostic("EXCELGEN022");
                Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
                Assert.Contains($"on '{owner}'", diagnostic.GetMessage(), StringComparison.Ordinal);
            }
            else
            {
                result.HasNoGeneratorDiagnostics();
            }

            result.Compiles();
        }
    }

    [Fact]
    public void Project_defaults_can_allow_order_gaps()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [assembly: ExcelDefaults(AllowOrderGaps = true)]
            [ExcelClass] public class A { [ExcelColumn(Order = 3)] public int Value { get; set; } }
            """);

        result.HasNoGeneratorDiagnostics();
    }
}
