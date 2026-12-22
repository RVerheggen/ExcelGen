// Built by test-package.ps1 against the packed ExcelGen package. Keep the syntax compatible with the .NET 8 SDK (C# 12).
using System.IO.Compression;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

var orders = new List<Order> { new(7, "Widget", DayOfWeek.Friday) { Date = new DateTime(2020, 1, 2) } };
var workbook = orders.ToExcel();
workbook.AddSheet("Second", orders);

using var stream = new MemoryStream();
workbook.SaveTo(stream);
stream.Position = 0;
using var archive = new ZipArchive(stream);
using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet2.xml")!.Open());
var sheet = reader.ReadToEnd();

foreach (var expected in new[] { "<v>7</v>", ">Product name</t>", ">Widget</t>", ">Friday</t>", "<v>43832</v>" })
{
    if (!sheet.Contains(expected, StringComparison.Ordinal))
    {
        Console.Error.WriteLine($"Missing {expected} in {sheet}");
        return 1;
    }
}

Console.WriteLine($"Exported on .NET {Environment.Version}");
return 0;

public abstract record Entity([property: ExcelColumn] int Id);

[ExcelClass(AutoSizeColumns = true)]
public record Order(
    int Id,
    [property: ExcelColumn(ColumnName = "Product name")] string Product,
    [property: ExcelColumn] DayOfWeek Day) : Entity(Id)
{
    [ExcelColumn]
    public DateTime Date { get; init; }
}
