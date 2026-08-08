using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class DiagnosticsTests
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
    public void Reports_unsupported_property_type()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person { [ExcelColumn] public Guid Id { get; set; } }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN003");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("Guid", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Allows_supported_primitive_enum_and_nullable_property_types()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen.Abstractions;
            enum Status { Unknown, Active }
            [ExcelClass] public class Person
            {
                [ExcelColumn] public int Id { get; set; }
                [ExcelColumn] public decimal? Salary { get; set; }
                [ExcelColumn] public DateTime? BirthDate { get; set; }
                [ExcelColumn] public Status Status { get; set; }
            }
            """);

        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN003");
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

        var diagnostic = result.SingleDiagnostic("EXCELGEN005");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-2)]
    public void Reports_an_explicit_negative_column_order(int order)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = {{order}})] public string Name { get; set; } = "";
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN006");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains(order.ToString(), diagnostic.GetMessage(), StringComparison.Ordinal);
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

    [Fact]
    public void Reports_an_invalid_header_background_color()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass(HeaderBackgroundColor = "blue")] public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        var diagnostic = result.SingleDiagnostic("EXCELGEN002");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }
}
