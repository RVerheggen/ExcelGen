using ExcelGen.Abstractions;

namespace ExcelGen.Samples;

[ExcelClass(AutoSizeColumns = false)]
public class Book
{
    public required string Title { get; set; }
    public required string Author { get; set; }
    public int PageCount { get; set; }
    public bool IsHardcover { get; set; }
}