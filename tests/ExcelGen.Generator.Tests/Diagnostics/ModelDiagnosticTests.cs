using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class ModelDiagnosticTests
{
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

        result.ErrorDiagnostic("EXCELGEN014");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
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

        result.ErrorDiagnostic("EXCELGEN014");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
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

        var diagnostics = result.GeneratorDiagnostics
            .Where(diagnostic => diagnostic.Id == "EXCELGEN015")
            .ToArray();
        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.True(diagnostic.Location.IsInSource);
        });
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.DoesNotEmitSource("ExcelGen_Dispatcher.g.cs");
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

        result.ErrorDiagnostic("EXCELGEN014");
        result.EmitsSource("ValidPerson_ExcelMapper.g.cs");
        result.DoesNotEmitSource("InvalidPerson_ExcelMapper.g.cs");
        result.EmitsSource("ExcelGen_Dispatcher.g.cs");
        result.Compiles();
    }

    [Fact]
    public void Reports_names_that_differ_only_in_case()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            namespace First { [ExcelClass] public class Person { [ExcelColumn] public int Age { get; set; } } }
            namespace Second { [ExcelClass] public class PERSON { [ExcelColumn] public int Age { get; set; } } }
            namespace Third { [ExcelClass] public class Book { [ExcelColumn] public int Pages { get; set; } } }
            """);

        var messages = result.GeneratorDiagnostics
            .Where(static diagnostic => diagnostic.Id == "EXCELGEN015")
            .Select(static diagnostic => diagnostic.GetMessage())
            .ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Contains(messages, static message => message.Contains("'First.Person'", StringComparison.Ordinal));
        result.EmitsSource("Book_ExcelMapper.g.cs");
        result.Compiles();
    }
}
