using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class AdditionalDiagnosticsTests
{
    [Fact]
    public void Reports_zero_as_a_non_positive_column_order()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Order = 0)] public string Name { get; set; } = "";
            }
            """);

        AssertError(result, "EXCELGEN006");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        AssertDoesNotEmit(result, "ExcelGen_Dispatcher.g.cs");
        result.Compiles();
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

        AssertError(result, "EXCELGEN007");
        Assert.DoesNotContain(result.GeneratorDiagnostics, diagnostic => diagnostic.Id == "EXCELGEN003");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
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
    public void Reports_non_positive_explicit_width(double width)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(Width = {{width}})] public string Name { get; set; } = "";
            }
            """);

        AssertError(result, "EXCELGEN009");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        result.Compiles();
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

        AssertError(result, "EXCELGEN010");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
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

        AssertError(result, "EXCELGEN011");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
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
        AssertEmits(result, "Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Theory]
    [InlineData("[ExcelColumn] public static string Name { get; set; } = \"\";")]
    [InlineData("[ExcelColumn] public string this[int index] => index.ToString();")]
    [InlineData("[ExcelColumn] private string Name { get; set; } = \"\";")]
    [InlineData("[ExcelColumn] public string Name { private get; set; } = \"\";")]
    public void Reports_invalid_annotated_property_shapes(string property)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                {{property}}
            }
            """);

        AssertError(result, "EXCELGEN013");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        AssertDoesNotEmit(result, "ExcelGen_Dispatcher.g.cs");
        Assert.Null(result.RunResult.Results.Single().Exception);
        result.Compiles();
    }

    [Theory]
    [InlineData("[ExcelClass] internal class Person { [ExcelColumn] public string Name { get; set; } = \"\"; }")]
    [InlineData("[ExcelClass] public class Person<T> { [ExcelColumn] public T Name { get; set; } = default!; }")]
    [InlineData("[ExcelClass] public static class Person { [ExcelColumn] public static string Name { get; set; } = \"\"; }")]
    public void Reports_unsupported_top_level_model_shapes(string declaration)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            {{declaration}}
            """);

        AssertError(result, "EXCELGEN014");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        Assert.Null(result.RunResult.Results.Single().Exception);
        result.Compiles();
    }

    [Fact]
    public void Reports_nested_model_type()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            public class Container
            {
                [ExcelClass] public class Person
                {
                    [ExcelColumn] public string Name { get; set; } = "";
                }
            }
            """);

        AssertError(result, "EXCELGEN014");
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        result.Compiles();
    }

    [Fact]
    public void Reports_duplicate_generated_names_without_crashing()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            namespace First
            {
                [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            }
            namespace Second
            {
                [ExcelClass] public class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            }
            """);

        Assert.Equal(2, result.GeneratorDiagnostics.Count(diagnostic => diagnostic.Id == "EXCELGEN015"));
        Assert.All(
            result.GeneratorDiagnostics.Where(diagnostic => diagnostic.Id == "EXCELGEN015"),
            diagnostic =>
            {
                Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
                Assert.True(diagnostic.Location.IsInSource);
            });
        AssertDoesNotEmit(result, "Person_ExcelMapper.g.cs");
        AssertDoesNotEmit(result, "ExcelGen_Dispatcher.g.cs");
        Assert.Null(result.RunResult.Results.Single().Exception);
        result.Compiles();
    }

    [Fact]
    public void Generates_valid_types_when_another_type_is_rejected()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class ValidPerson
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            [ExcelClass] internal class InvalidPerson
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        AssertError(result, "EXCELGEN014");
        AssertEmits(result, "ValidPerson_ExcelMapper.g.cs");
        AssertDoesNotEmit(result, "InvalidPerson_ExcelMapper.g.cs");
        AssertEmits(result, "ExcelGen_Dispatcher.g.cs");
        result.Compiles();
    }

    private static void AssertError(GeneratorTestContext result, string id)
    {
        var diagnostic = result.SingleDiagnostic(id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.True(diagnostic.Location.IsInSource);
    }

    private static void AssertEmits(GeneratorTestContext result, string hintName) =>
        Assert.Contains(
            result.RunResult.Results.Single().GeneratedSources,
            source => source.HintName == hintName);

    private static void AssertDoesNotEmit(GeneratorTestContext result, string hintName) =>
        Assert.DoesNotContain(
            result.RunResult.Results.Single().GeneratedSources,
            source => source.HintName == hintName);
}
