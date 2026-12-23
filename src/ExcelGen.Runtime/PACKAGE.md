# ExcelGen

ExcelGen is a C# source generator that turns annotated classes and records into fast, strongly typed Excel exports.

- No reflection, and compatible with trimming and Native AOT
- Writes .xlsx files directly, without other packages
- Low memory use: rows are written straight to the file
- Optional stronger compression for smaller files
- Mistakes in the configuration show up as compiler errors and warnings

```csharp
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

[ExcelClass(AutoSizeColumns = true)]
public class Person
{
    [ExcelColumn(ColumnName = "Full name", Order = 1)]
    public string Name { get; set; } = "";

    [ExcelColumn(Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }
}

people.ToExcel().SaveAs("people.xlsx");
```

Several sheets in one workbook:

```csharp
var workbook = WorkbookFactory.Create();
workbook.AddSheet("People", people);
workbook.AddSheet("Books", books);
workbook.SaveTo(stream);
```

Your data is read when you save, so keep a database connection open until then. For smaller files that take longer to write, pass `CompressionLevel.Optimal` when saving.

## Requirements

- .NET 8 SDK or later, or Visual Studio 2022 version 17.3 or later
- Projects targeting .NET 8 or later, or anything else that supports .NET Standard 2.0

See the [documentation](https://github.com/RVerheggen/ExcelGen/tree/master/docs) for all options and diagnostics.
