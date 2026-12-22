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

    private static object Invoke(Type type, string method) =>
        type.GetMethod(method, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;

    private static int CountOccurrences(string text, string value) =>
        text.Split(value).Length - 1;
}
