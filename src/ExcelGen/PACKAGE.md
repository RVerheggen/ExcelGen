# ExcelGen

Turn annotated classes into fast, strongly typed Excel exports. ExcelGen is a C# source generator, so the export code is written while you compile and nothing is looked up at runtime.

```csharp
using ExcelGen;

[ExcelClass(AutoSizeColumns = true)]
public class Person
{
    [ExcelColumn(Name = "Full name")]
    public string Name { get; set; } = "";

    [ExcelColumn(Name = "Date of birth", Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }
}
```

```csharp
people.ToExcel().SaveAs("people.xlsx");
```

## Why ExcelGen

- **Little code:** describe the columns with attributes and export any list in one line.
- **Fast, with low memory use:** rows are written straight to the file.
- **No reflection:** works with trimming and Native AOT.
- **Early feedback:** mistakes such as duplicate columns or invalid colors are compiler errors and warnings, and your editor can fix many of them.
- **No other packages:** Excel does not need to be installed either.

## Several sheets

```csharp
var workbook = new ExcelWorkbook();
workbook.AddSheet("People", people);
workbook.AddSheet("Books", books);
workbook.SaveTo(stream);
```

Your data is read when you save, so keep a database connection open until then. For smaller files that take longer to write, pass `CompressionLevel.Optimal` when saving.

## Values of other objects

```csharp
[ExcelColumn(Path = "Name", Name = "Customer")]
[ExcelColumn(Path = "Address.City", Name = "City")]
public Customer? Customer { get; set; }
```

## Formulas

Names in braces are other columns in the same row, and mistakes are compiler errors:

```csharp
[ExcelColumn(Formula = "{Price} * {Quantity}")]
public decimal Amount => Price * Quantity;
```

## Different columns per export

```csharp
people.ToExcel(columns =>
{
    columns.Name.Header = "Employee";
    columns.BirthDate.Remove();
}).SaveAs("people.xlsx");
```

## Rows straight from a database

On .NET 8 and higher, rows can be written as they come in, so they are never in memory all at once:

```csharp
await db.Orders.AsNoTracking().AsAsyncEnumerable().ToExcel().SaveAsAsync("orders.xlsx");
```

## Benchmarks

Exporting 50,000 rows with 10 columns:

| Library | Time | Memory allocated |
|---|---:|---:|
| **ExcelGen** | **29 ms** | **0.009 MB** |
| SpreadCheetah | 33 ms | 0.011 MB |
| LargeXlsx | 36 ms | 0.1 MB |
| MiniExcel | 103 ms | 181 MB |
| Open XML SDK (streaming) | 296 ms | 188 MB |
| EPPlus 4 | 586 ms | 206 MB |
| ClosedXML | 648 ms | 494 MB |
| NPOI | 1,159 ms | 687 MB |

Most of these libraries can do more than create files from lists of objects, which is all ExcelGen does. See the [benchmark page](https://rverheggen.github.io/ExcelGen/Benchmarks.html) for versions, file sizes and other details.

## Requirements

- .NET 8 SDK or later, or Visual Studio 2022 version 17.3 or later
- Projects targeting .NET 8 or later, or anything else that supports .NET Standard 2.0

See the [documentation](https://rverheggen.github.io/ExcelGen/) for all options and diagnostics.
