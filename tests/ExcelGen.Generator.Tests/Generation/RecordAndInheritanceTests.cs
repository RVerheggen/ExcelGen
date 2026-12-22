using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class RecordAndInheritanceTests
{
    [Theory]
    [InlineData("public record Person([property: ExcelColumn] string Name);")]
    [InlineData("public record class Person { [ExcelColumn] public string Name { get; init; } = \"\"; }")]
    [InlineData("public sealed record Person { [ExcelColumn] public required string Name { get; init; } }")]
    public void Generates_code_for_records(string declaration)
    {
        var result = Run($"[ExcelClass] {declaration}");

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(["Name"], Columns(result, "Person"));
    }

    [Fact]
    public void Reports_records_without_columns()
    {
        var result = Run("[ExcelClass] public record Person(string Name);");

        result.SingleDiagnostic("EXCELGEN001");
    }

    [Fact]
    public void Places_inherited_columns_first_across_several_levels()
    {
        var result = Run("""
            [ExcelClass] public class Manager : Employee { [ExcelColumn] public int Reports { get; set; } }
            public class Employee : Entity<int> { [ExcelColumn] public string Name { get; set; } = ""; }
            public abstract class Entity<T> { [ExcelColumn] public T Id { get; set; } = default!; public int Ignored { get; set; } }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(["Id", "Name", "Reports"], Columns(result, "Manager"));
    }

    [Fact]
    public void Inherits_columns_between_records()
    {
        var result = Run("""
            public record Entity([property: ExcelColumn] int Id);
            [ExcelClass] public record Person(int Id, [property: ExcelColumn] string Name) : Entity(Id);
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(["Id", "Name"], Columns(result, "Person"));
    }

    [Fact]
    public void Explicit_order_applies_across_the_hierarchy()
    {
        var result = Run("""
            public class Entity { [ExcelColumn] public int Id { get; set; } }
            [ExcelClass] public class Person : Entity { [ExcelColumn(Order = 1)] public string Name { get; set; } = ""; }
            """);

        result.Compiles();
        Assert.Equal(["Name", "Id"], Columns(result, "Person"));
    }

    [Fact]
    public void Reports_order_conflicts_between_base_and_derived_columns()
    {
        var result = Run("""
            public class Entity { [ExcelColumn(Order = 1)] public int Id { get; set; } }
            [ExcelClass] public class Person : Entity { [ExcelColumn(Order = 1)] public string Name { get; set; } = ""; }
            """);

        result.ErrorDiagnostic("EXCELGEN005");
    }

    [Fact]
    public void Override_keeps_its_position_and_inherits_or_replaces_the_attribute()
    {
        var result = Run("""
            public class Entity
            {
                [ExcelColumn(ColumnName = "Base code")] public virtual string Code { get; set; } = "";
                [ExcelColumn(ColumnName = "Base label")] public virtual string Label { get; set; } = "";
            }
            [ExcelClass] public class Person : Entity
            {
                [ExcelColumn] public int Age { get; set; }
                public override string Code { set { } }
                [ExcelColumn(ColumnName = "New label")] public override string Label { get; set; } = "";
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(["Code", "Label", "Age"], Columns(result, "Person"));
        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        Assert.Contains("Base code", source, StringComparison.Ordinal);
        Assert.Contains("New label", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Base label", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Hidden_base_columns_are_not_exported()
    {
        var result = Run("""
            public class Entity
            {
                [ExcelColumn] public int Replaced { get; set; }
                [ExcelColumn] public int Removed { get; set; }
                [ExcelColumn] public int Kept { get; set; }
            }
            [ExcelClass] public class Person : Entity
            {
                [ExcelColumn] public new string Replaced { get; set; } = "";
                public new string Removed { get; set; } = "";
                private new string Kept { get; set; } = "";
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(["Kept", "Replaced"], Columns(result, "Person"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Inherits_and_validates_columns_from_another_project(bool useCompilationReference)
    {
        var library = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            namespace Lib;
            public class Valid { [ExcelColumn] public int Id { get; set; } }
            public class Invalid { [ExcelColumn(Width = -1)] public int Id { get; set; } }
            """, "Lib");
        var reference = useCompilationReference
            ? library.UpdatedCompilation.ToMetadataReference()
            : library.ToReference();

        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            namespace App;
            [ExcelClass] public class Good : Lib.Valid { [ExcelColumn] public string Name { get; set; } = ""; }
            [ExcelClass] public class Bad : Lib.Invalid { }
            """, "App", reference);

        Assert.Null(result.RunResult.Results.Single().Exception);
        result.ErrorDiagnostic("EXCELGEN009");
        result.Compiles();
        Assert.Equal(["Id", "Name"], Columns(result, "Good"));
    }

    private static GeneratorTestContext Run(string declarations) =>
        GeneratorTestHarness.Run($"using ExcelGen.Abstractions; namespace Demo; {declarations}");

    private static string[] Columns(GeneratorTestContext result, string typeName) =>
        Regex.Matches(
                result.GeneratedSource($"{typeName}_ExcelMapper.g.cs"),
                @"SetCellValue\(ws, rowIndex, \d+, item\.(\w+)\)",
                RegexOptions.None,
                TimeSpan.FromSeconds(1))
            .Select(static match => match.Groups[1].Value)
            .ToArray();
}
