using ExcelGen.Abstractions;

namespace ExcelGen.Samples;

[ExcelClass(
    AutoSizeColumns = true,
    FontSize = 13,
    HeaderBackgroundColor = ExcelColorConstants.Cyan,
    AllowOrderGaps = true,
    WrapText = WrapText.Wrap)]
public class Person
{
    [ExcelColumn(
        ColumnName = "Full Name",
        Width = 50,
        Order = 1,
        HorizontalAlignment = ExcelHorizontalAlignment.Left,
        VerticalAlignment = ExcelVerticalAlignment.Center,
        WrapText = WrapText.None)]
    public required string Name { get; set; }

    [ExcelColumn(Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }

    [ExcelColumn(Order = 5, IsHidden = true)]
    public decimal Salary { get; set; }
}
