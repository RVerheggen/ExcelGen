using ExcelGen.Abstractions;

namespace ExcelGen.Samples;

[ExcelClass(AutoSizeColumns = false)]
public class Book
{
    [ExcelColumn]
    public required string Title { get; set; }

    [ExcelColumn]
    public required string Author { get; set; }

    [ExcelColumn]
    public int PageCount { get; set; }

    [ExcelColumn]
    public bool IsHardcover { get; set; }
}
