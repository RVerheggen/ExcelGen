using ExcelGen.Abstractions;

namespace ExcelGen.Samples;

[ExcelClass(AutoSizeColumns = true, FontSize = 13, HeaderBackgroundColor =  ExcelColorConstants.Cyan, AllowOrderGaps = true)]
public class Person
{
    [ExcelColumn(ColumnName = "Full Name", Width = 50, Order = 1)]
    public required string Name { get; set; }

    [ExcelColumn(Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }

    [ExcelColumn(Order = 5)]
    public decimal Salary { get; set; }
}
