using System.Reflection;
using BenchmarkDotNet.Attributes;
using ClosedXML.Excel;

namespace ExcelGen.Benchmarks;

/// <summary>Reads every file back, because a comparison is only fair when all libraries write the same content.</summary>
internal static class Verification
{
    public static int Run(int rows)
    {
        var failures = 0;
        var orders = Order.Create(rows);
        foreach (var method in typeof(ExportBenchmarks).GetMethods().Where(m => m.IsDefined(typeof(BenchmarkAttribute))))
        {
            var benchmarks = new ExportBenchmarks { Rows = rows };
            benchmarks.Setup();
            method.Invoke(benchmarks, null);
            var field = typeof(ExportBenchmarks).GetField("stream", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var bytes = ((MemoryStream)field.GetValue(benchmarks)!).ToArray();
            // MiniExcel has no option for a bold header.
            var difference = FindDifference(bytes, orders, boldHeader: method.Name != nameof(ExportBenchmarks.MiniExcel));
            failures += difference is null ? 0 : 1;
            Console.WriteLine($"{method.Name,-22} {bytes.Length / 1024d,10:N0} KB  {difference ?? "same content"}");
        }

        return failures;
    }

    private static string? FindDifference(byte[] bytes, List<Order> orders, bool boldHeader)
    {
        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = workbook.Worksheets.Single();
        for (var i = 0; i < Order.Headers.Length; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            if (cell.GetText() != Order.Headers[i] || cell.Style.Font.Bold != boldHeader)
            {
                return $"header {i + 1}: '{cell.Value}', bold {cell.Style.Font.Bold}";
            }
        }

        if (sheet.LastRowUsed()!.RowNumber() != orders.Count + 1 || sheet.LastColumnUsed()!.ColumnNumber() != Order.Headers.Length)
        {
            return $"size {sheet.RangeUsed()}";
        }

        for (var i = 0; i < orders.Count; i++)
        {
            var o = orders[i];
            XLCellValue[] expected = [o.Id, o.Number, o.Customer, o.City, o.Product, o.Quantity, o.Price, o.Weight, o.IsPaid, o.Date];
            for (var c = 0; c < expected.Length; c++)
            {
                var actual = sheet.Cell(i + 2, c + 1).Value;
                var same = expected[c].IsNumber && actual.IsNumber
                    ? Math.Abs(expected[c].GetNumber() - actual.GetNumber()) < 1e-9
                    : expected[c].Equals(actual);
                if (!same)
                {
                    return $"row {i + 2} {Order.Headers[c]}: {actual.Type} '{actual}' instead of {expected[c].Type} '{expected[c]}'";
                }
            }

            var format = sheet.Cell(i + 2, Order.Headers.Length).Style.NumberFormat.Format;
            if (!string.Equals(format, Order.DateFormat, StringComparison.OrdinalIgnoreCase))
            {
                return $"row {i + 2} date format '{format}'";
            }
        }

        return null;
    }
}
