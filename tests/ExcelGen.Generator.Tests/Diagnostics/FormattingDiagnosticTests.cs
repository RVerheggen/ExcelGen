using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class FormattingDiagnosticTests
{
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

    [Theory]
    [InlineData("bool?", "Flag")]
    [InlineData("Status?", "Status")]
    public void Reports_unsupported_nullable_formatting(string propertyType, string propertyName)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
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
    public void Allows_nullable_numeric_and_date_formatting()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "0.00")] public decimal? Salary { get; set; }
                [ExcelColumn(Format = "yyyy-MM-dd")] public DateTime? BirthDate { get; set; }
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }

    [Fact]
    public void Does_not_duplicate_unsupported_type_diagnostic_for_nullable_formatting()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Format = "D")] public Guid? Id { get; set; }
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
            using ExcelGen.Abstractions;
            [ExcelClass(FontSize = {{fontSize}})] public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        result.ErrorDiagnostic("EXCELGEN010");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.Compiles();
    }
}
