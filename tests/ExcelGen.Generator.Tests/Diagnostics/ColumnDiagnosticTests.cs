using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class ColumnDiagnosticTests
{
    [Fact]
    public void Reports_no_mappable_properties()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person { }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN001");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("no public readable instance properties", diagnostic.GetMessage(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reports_no_mappable_properties_when_public_properties_are_not_annotated()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person { public string Name { get; set; } = ""; }
            """);

        result.SingleDiagnostic("EXCELGEN001");
    }

    [Fact]
    public void Reports_duplicate_column_names_case_insensitively()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(ColumnName = "Name")] public string FirstName { get; set; } = "";
                [ExcelColumn(ColumnName = "name")] public string LastName { get; set; } = "";
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN004");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("Name", diagnostic.GetMessage(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reports_duplicate_column_orders()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = 1)] public string FirstName { get; set; } = "";
                [ExcelColumn(Order = 1)] public string LastName { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN005");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-2)]
    [InlineData(16_385)]
    [InlineData(int.MaxValue)]
    public void Reports_explicit_column_orders_excel_does_not_have(int order)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = {{order}})] public string Name { get; set; } = "";
            }
            """);

        var diagnostic = result.ErrorDiagnostic("EXCELGEN006");
        Assert.Contains(order.ToString(), diagnostic.GetMessage(), StringComparison.Ordinal);
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.DoesNotEmitSource("ExcelGen_Dispatcher.g.cs");
        result.Compiles();
    }

    [Fact]
    public void Reports_unfilled_column_order_gaps()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = 1)] public string FirstName { get; set; } = "";
                [ExcelColumn(Order = 3)] public string LastName { get; set; } = "";
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN008");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("2", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Does_not_report_order_gaps_when_the_class_allows_them()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass(AllowOrderGaps = true)] public class Person
            {
                [ExcelColumn(Order = 1)] public string FirstName { get; set; } = "";
                [ExcelColumn(Order = 3)] public string LastName { get; set; } = "";
            }
            """);

        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN008");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Reports_non_positive_explicit_width(double width)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Width = {{width}})] public string Name { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN009");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Reports_empty_explicit_column_name(string columnName)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(ColumnName = "{{columnName}}")] public string Name { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN011");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Warns_for_empty_format_and_still_generates(string format)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "{{format}}")] public int Value { get; set; }
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN012");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        result.EmitsSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Fact]
    public void Does_not_list_gaps_up_to_an_impossible_order()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = 1)] public string Name { get; set; } = "";
                [ExcelColumn(Order = int.MaxValue)] public int Age { get; set; }
            }
            """);

        result.ErrorDiagnostic("EXCELGEN006");
        Assert.DoesNotContain(result.GeneratorDiagnostics, static diagnostic => diagnostic.Id == "EXCELGEN008");
    }

    [Fact]
    public void A_header_color_without_columns_does_not_stop_other_types()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass(HeaderBackgroundColor = "#FF0000")] public class Empty { }
            [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            """);

        result.SingleDiagnostic("EXCELGEN001");
        result.EmitsSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }
}
