using System.Reflection;
using System.Runtime.Versioning;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public sealed class MemoryTests
{
    // These exports allocate 10 to 13 KB. The margin allows for differences between .NET versions.
    private const long MaximumBytes = 16 * 1024;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Exports_allocate_little_memory_however_many_rows_they_have(bool autoSize)
    {
        var framework = typeof(ExcelGenRuntime).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
        Assert.SkipWhen(
            framework.StartsWith(".NETStandard", StringComparison.Ordinal),
            "The build for older frameworks needs temporary text for numbers and dates.");

        var few = MeasureExport(rows: 100, autoSize);
        var many = MeasureExport(rows: 10_000, autoSize);

        Assert.True(few <= MaximumBytes, $"100 rows allocated {few:N0} bytes, the maximum is {MaximumBytes:N0}");
        Assert.True(many <= MaximumBytes, $"10,000 rows allocated {many:N0} bytes, the maximum is {MaximumBytes:N0}");
    }

    private static long MeasureExport(int rows, bool autoSize)
    {
        var items = Enumerable.Range(1, rows).ToArray();
        var date = new DateTime(2024, 1, 1);

        // The first exports also allocate things that are kept for later ones, so use the lowest of a few.
        var lowest = long.MaxValue;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Export();
            lowest = Math.Min(lowest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return lowest;

        void Export()
        {
            var workbook = WorkbookFactory.Create();
            ExcelGenRuntime.AddSheet(workbook, "Data", items, (worksheet, values) =>
            {
                if (autoSize)
                    ExcelGenRuntime.EnableColumnAutoSize(worksheet);

                ExcelGenRuntime.SetColumnNumberFormat(worksheet, 6, "dd-MM-yyyy");
                ExcelGenRuntime.SetHeaderCell(worksheet, 1, 1, "Header");
                var row = 2;
                foreach (var value in values)
                {
                    ExcelGenRuntime.SetCellValue(worksheet, row, 1, "Text & more");
                    ExcelGenRuntime.SetCellValue(worksheet, row, 2, value);
                    ExcelGenRuntime.SetCellValue(worksheet, row, 3, value * 1.25m);
                    ExcelGenRuntime.SetCellValue(worksheet, row, 4, value / 3d);
                    ExcelGenRuntime.SetCellValue(worksheet, row, 5, value % 2 == 0);
                    ExcelGenRuntime.SetCellValue(worksheet, row, 6, date.AddDays(value % 1000));
                    ExcelGenRuntime.SetCellValue(worksheet, row, 7, date.AddMinutes(value));
                    ExcelGenRuntime.SetCellValue(worksheet, row, 8, TimeSpan.FromMinutes(value));
                    row++;
                }
            });
            workbook.SaveTo(Stream.Null);
        }
    }
}
