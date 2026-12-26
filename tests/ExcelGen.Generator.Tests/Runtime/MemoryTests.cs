using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public sealed class MemoryTests
{
    // These exports allocate 10 to 14 KB. The margin allows for differences between .NET versions.
    private const long MaximumBytes = 20 * 1024;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Exports_allocate_little_memory_however_many_rows_they_have(bool autoSize)
    {
        var framework = typeof(ExcelGenRuntime).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
        Assert.SkipWhen(
            framework.StartsWith(".NETStandard", StringComparison.Ordinal),
            "The build for older frameworks needs temporary text for numbers and dates.");

        var export = CreateExport(autoSize);

        foreach (var rows in new[] { 100, 10_000 })
        {
            var allocated = Measure(export(rows));
            Assert.True(allocated <= MaximumBytes, $"{rows:N0} rows allocated {allocated:N0} bytes, the maximum is {MaximumBytes:N0}");
        }
    }

    private static long Measure(Func<ExcelWorkbook> export)
    {
        // The first exports also allocate things that are kept for later ones, so use the lowest of a few.
        var lowest = long.MaxValue;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            export().SaveTo(Stream.Null);
            lowest = Math.Min(lowest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return lowest;
    }

    /// <summary>Compiles generated code, so it is measured the same way as in a real project.</summary>
    private static Func<int, Func<ExcelWorkbook>> CreateExport(bool autoSize)
    {
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.Linq;
            using ExcelGen.Abstractions;
            using ExcelGen.Runtime;
            namespace Demo;
            [ExcelClass(AutoSizeColumns = {{(autoSize ? "true" : "false")}})] public class Row
            {
                [ExcelColumn] public string Text { get; set; } = "";
                [ExcelColumn] public int Number { get; set; }
                [ExcelColumn] public decimal? Price { get; set; }
                [ExcelColumn] public double Weight { get; set; }
                [ExcelColumn] public bool Paid { get; set; }
                [ExcelColumn(Format = "dd-MM-yyyy")] public DateTime Date { get; set; }
                [ExcelColumn] public DateTime? Moment { get; set; }
                [ExcelColumn] public DayOfWeek Day { get; set; }
                [ExcelColumn] public DayOfWeek? OptionalDay { get; set; }
                [ExcelColumn] public TimeSpan Duration { get; set; }
                [ExcelColumn] public TimeSpan? OptionalDuration { get; set; }
                [ExcelColumn] public DateOnly Start { get; set; }
                [ExcelColumn] public TimeOnly? Alarm { get; set; }
                [ExcelColumn] public DateTimeOffset? Changed { get; set; }
                [ExcelColumn] public Uri? Website { get; set; }
            }
            public static class Export
            {
                public static Func<ExcelWorkbook> Create(int count)
                {
                    var rows = Enumerable.Range(1, count).Select(i => new Row
                    {
                        Text = "Text & more", Number = i, Price = i * 1.25m, Weight = i / 3d, Paid = i % 2 == 0,
                        Date = new DateTime(2024, 1, 1).AddDays(i % 1000), Moment = new DateTime(2024, 1, 1).AddMinutes(i),
                        Day = (DayOfWeek)(i % 7), OptionalDay = i % 2 == 0 ? DayOfWeek.Friday : null,
                        Duration = TimeSpan.FromMinutes(i), OptionalDuration = i % 2 == 0 ? TimeSpan.FromHours(1) : null,
                        Start = new DateOnly(2024, 1, 1).AddDays(i % 1000), Alarm = i % 2 == 0 ? new TimeOnly(i % 24, 30) : null,
                        Changed = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(2)).AddMinutes(i),
                        Website = i % 2 == 0 ? new Uri("https://example.com/orders?id=" + i + "&view=all") : null,
                    }).ToList();
                    return () => rows.ToExcel();
                }
            }
            """);

        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken).Success);
        assembly.Position = 0;
        return new AssemblyLoadContext("Memory").LoadFromStream(assembly)
            .GetType("Demo.Export")!
            .GetMethod("Create")!
            .CreateDelegate<Func<int, Func<ExcelWorkbook>>>();
    }
}
