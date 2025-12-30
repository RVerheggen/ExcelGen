using ExcelGen.Abstractions;

namespace ExcelGen.Samples;

[ExcelClass(AutoSizeColumns = true, FontSize = 11)]
public partial class Person
{
    [ExcelColumn(ColumnName = "Full Name", Width = 25)]
    public required string Name { get; set; }

    [ExcelColumn(Format = "yyyy-MM-dd")]
    public DateTime BirthDate { get; set; }

    [ExcelColumn]
    public decimal Salary { get; set; }
}
