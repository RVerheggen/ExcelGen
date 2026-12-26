using System.Reflection;
using System.Runtime.Loader;
using ExcelGen.Abstractions;

namespace ExcelGen.Generator.Tests;

public class EnumGenerationTests
{
    [Fact]
    public void Generated_names_match_to_string_for_every_kind_of_value()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
            namespace Demo;
            public enum Plain { First, @class, [Obsolete("old", true)] Old }
            [Flags] public enum Access : byte { None = 0, Read = 1, Write = 2, All = 3, Extra = 8 }
            public enum Shared { A = 1, B = 1, C = 2 }
            public enum Large : ulong { Max = ulong.MaxValue }
            public enum Negative : long { Min = long.MinValue, MinusOne = -1 }
            [ExcelClass] public class Row
            {
                [ExcelColumn] public Plain Plain { get; set; }
                [ExcelColumn] public Access Access { get; set; }
                [ExcelColumn] public Shared Shared { get; set; }
                [ExcelColumn] public Large Large { get; set; }
                [ExcelColumn] public Negative Negative { get; set; }
                [ExcelColumn] public Plain? Optional { get; set; }
                [ExcelColumn] public DayOfWeek? Day { get; set; }
            }
            public static class Export
            {
                private static readonly List<Row> Rows = new()
                {
                    new() { Plain = Plain.@class, Access = Access.All, Shared = Shared.A, Large = Large.Max, Negative = Negative.Min, Optional = Plain.First, Day = DayOfWeek.Friday },
                    new() { Plain = (Plain)2, Access = Access.Read | Access.Extra, Shared = Shared.C, Large = 0, Negative = Negative.MinusOne },
                    new() { Plain = (Plain)99, Access = Access.None, Shared = 0, Large = (Large)7, Negative = (Negative)5, Day = (DayOfWeek)(-3) },
                };
                public static ExcelWorkbook Write() => Rows.ToExcel();
                public static string[][] Expected() => Rows.Select(row => new[]
                {
                    row.Plain.ToString(), row.Access.ToString(), row.Shared.ToString(), row.Large.ToString(),
                    row.Negative.ToString(), row.Optional?.ToString() ?? "", row.Day?.ToString() ?? ""
                }).ToArray();
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(1, CountOccurrences(result.GeneratedSource("Row_ExcelMapper.g.cs"), "GetEnumName(global::Demo.Plain? value)"));

        using var assemblyBytes = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assemblyBytes, cancellationToken: TestContext.Current.CancellationToken).Success);
        assemblyBytes.Position = 0;
        var export = new AssemblyLoadContext("Enums").LoadFromStream(assemblyBytes).GetType("Demo.Export")!;
        var expected = (string[][])Invoke(export, "Expected");

        using var file = ExcelFile.Open((ExcelWorkbook)Invoke(export, "Write"));
        var actual = Enumerable.Range(2, expected.Length)
            .Select(row => Enumerable.Range(1, 7).Select(column => file.Worksheet(1).Cell(row, column).GetString()).ToArray())
            .ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Display_names_replace_the_names_of_enum_values()
    {
        var texts = Export("""
            public static class Texts
            {
                public static string Translated => "Vertaald";
                public static string? Missing => null;
                internal static string Hidden => "x";
            }
            internal static class InternalTexts { public static string Translated => "x"; }
            public enum Status
            {
                Plain,
                [Display(Name = "In \"progress\" & more")] InProgress,
                [Display(Description = "Long text", ShortName = "Short")] OnlyOthers,
                [Display(Name = "")] Empty,
                [Display(Name = "Translated", ResourceType = typeof(Texts))] FromResource,
                [Display(Name = "Missing", ResourceType = typeof(Texts))] MissingText,
                [Display(Name = "Hidden", ResourceType = typeof(Texts))] HiddenText,
                [Display(Name = "Translated", ResourceType = typeof(InternalTexts))] InternalResource,
                [Display(Name = "Nope", ResourceType = typeof(Texts))] UnknownText,
                [System.ComponentModel.Description("Long text")] Described,
                [System.ComponentModel.Description("Long text"), Display(Name = "Both")] DescribedToo,
                Shared = 50,
                [Display(Name = "Shared text")] SharedToo = 50
            }
            """, "Status", "Enum.GetValues<Status>().Distinct().OrderBy(value => value)");

        Assert.Equal(
            [
                "Plain", "In \"progress\" & more", "OnlyOthers", "Empty", "Vertaald", "MissingText", "HiddenText",
                "InternalResource", "UnknownText", "Described", "Both", "Shared text"
            ],
            texts);
    }

    [Fact]
    public void Combined_flags_without_a_member_keep_their_names()
    {
        var texts = Export(
            "[Flags] public enum Access { [Display(Name = \"Can read\")] Read = 1, Write = 2, [Display(Name = \"Everything\")] All = 7 }",
            "Access",
            "new[] { Access.Read, Access.Read | Access.Write, Access.All }");

        Assert.Equal(["Can read", "Read, Write", "Everything"], texts);
    }

    [Fact]
    public void Changing_a_text_in_another_file_updates_the_generated_code()
    {
        const string Status = "public enum Status { [System.ComponentModel.DataAnnotations.Display(Name = \"Old\")] Active }";
        var result = GeneratorTestHarness.RunAfterEdit(
            [
                "using ExcelGen.Abstractions; [ExcelClass] public class Row { [ExcelColumn] public Status Status { get; set; } }",
                Status
            ],
            editedSource: 1,
            Status.Replace("Old", "New", StringComparison.Ordinal));

        Assert.Contains(result.GeneratedSources, static source => source.SourceText.ToString().Contains("@\"New\"", StringComparison.Ordinal));
        Assert.DoesNotContain(result.GeneratedSources, static source => source.SourceText.ToString().Contains("@\"Old\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_the_display_attribute_of_the_system_is_used()
    {
        var texts = Export(
            """
            public enum Status { [Other.Display(Name = "Wrong")] Active }
            namespace Other { public class DisplayAttribute : Attribute { public string? Name { get; set; } } }
            """,
            "Status",
            "new[] { Status.Active }");

        Assert.Equal(["Active"], texts);
    }

    private static string[] Export(string declarations, string type, string values)
    {
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.ComponentModel.DataAnnotations;
            using System.Linq;
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
            [ExcelClass] public class Row { [ExcelColumn] public {{type}}? Value { get; set; } }
            public static class Program
            {
                public static ExcelWorkbook Run() => ({{values}}).Select(value => new Row { Value = value }).ToList().ToExcel();
            }
            {{declarations}}
            """);
        result.HasNoGeneratorDiagnostics();
        result.Compiles();

        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly).Success);
        assembly.Position = 0;
        var program = new AssemblyLoadContext("EnumTexts", isCollectible: true).LoadFromStream(assembly).GetType("Program")!;
        using var file = ExcelFile.Open((ExcelWorkbook)Invoke(program, "Run"));
        return file.Worksheet(1).RowsUsed().Skip(1).Select(static row => row.Cell(1).GetString()).ToArray();
    }

    private static object Invoke(Type type, string method) =>
        type.GetMethod(method, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;

    private static int CountOccurrences(string text, string value) =>
        text.Split(value).Length - 1;
}
