# ExcelGen

<img src="https://raw.githubusercontent.com/RVerheggen/ExcelGen/master/assets/icon.svg" alt="" width="96" align="right">

Turn annotated classes into fast, strongly typed Excel exports. ExcelGen is a C# source generator, so the export code is written while you compile and nothing is looked up at runtime.

[![NuGet](https://img.shields.io/nuget/v/ExcelGen?logo=nuget)](https://www.nuget.org/packages/ExcelGen)
[![CI](https://github.com/RVerheggen/ExcelGen/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/RVerheggen/ExcelGen/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/RVerheggen/ExcelGen/blob/master/LICENSE)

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
- **Fast, with low memory use:** rows are written straight to the file. See the [benchmarks](#benchmarks).
- **No reflection:** works with trimming and Native AOT.
- **Early feedback:** mistakes such as duplicate columns or invalid colors are [compiler errors and warnings](docs/Diagnostics.md), and your editor can [fix many of them](docs/Diagnostics.md#quick-fixes) (from version 1.3).
- **No other packages:** Excel does not need to be installed either.

## Installation

```shell
dotnet add package ExcelGen
```

You need the .NET 8 SDK or later, or Visual Studio 2022 version 17.3 or later. Projects can target .NET 8 or later, or anything else that supports .NET Standard 2.0. The build for .NET 8 and later uses the least memory.

## More examples

### Several sheets

Each list becomes its own sheet, in the order in which you add them:

```csharp
var workbook = new ExcelWorkbook();
workbook.AddSheet("People", people);
workbook.AddSheet("Books", books);
workbook.SaveAs("library.xlsx");
```

### Formatting

```csharp
[ExcelClass(AutoSizeColumns = true, FreezeHeader = true, AutoFilter = true, HeaderBackgroundColor = "#DDEBF7")]
public class Book
{
    [ExcelColumn(Order = 1, Width = 40, WrapText = true)]
    public string Title { get; set; } = "";

    [ExcelColumn(Order = 2, Format = "€ #,##0.00", HorizontalAlignment = ExcelHorizontalAlignment.Right)]
    public decimal Price { get; set; }

    [ExcelColumn(Order = 3, Name = "Reading time", Format = "[h]:mm")]
    public TimeSpan ReadingTime { get; set; }
}
```

See [Attributes](docs/Attributes.md) for all options and supported property types.

To use the same look for all exports in a project, set defaults once (from version 1.1):

```csharp
[assembly: ExcelDefaults(FontName = "Arial", AutoSizeColumns = true, HeaderBackgroundColor = "#DDEBF7")]
```

From version 1.2, this also works for the [formats of dates and decimals](docs/Attributes.md#default-formats). [Classes can still differ](docs/Attributes.md#exceldefaultsattribute) from these defaults.

### Formulas

From version 1.3, a column can have an Excel formula. Names in braces are other columns in the same row:

```csharp
[ExcelColumn(Formula = "{Price} * {Quantity}")]
public decimal Amount => Price * Quantity;
```

Mistakes in formulas are compiler errors. See [Formulas](docs/Formulas.md) for details.

### Values of other objects

From version 1.4, columns can show values of an object in a property:

```csharp
[ExcelColumn(Path = "Name", Name = "Customer")]
[ExcelColumn(Path = "Address.City", Name = "City")]
public Customer? Customer { get; set; }
```

See [Nested properties](docs/NestedProperties.md) for details.

### Different columns per export

From version 1.3, a single export can rename, hide or leave out columns, for example to keep salaries from some users:

```csharp
people.ToExcel(columns =>
{
    columns.Name.Header = "Naam";
    if (!user.IsManager)
        columns.Salary.Remove();
}).SaveAs("people.xlsx");
```

See [Column choices](docs/ColumnChoices.md) for all options.

### Streams and smaller files

```csharp
workbook.SaveTo(stream);             // any writable stream
var bytes = workbook.ToByteArray();

// Takes longer to write. CompressionLevel is in System.IO.Compression.
workbook.SaveAs("library.xlsx", CompressionLevel.Optimal);
```

In ASP.NET Core, use `SaveToAsync` for the response, which does not allow synchronous writing by default:

```csharp
app.MapGet("/people", async (HttpResponse response) =>
{
    response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    response.Headers.ContentDisposition = "attachment; filename=people.xlsx";
    await people.ToExcel().SaveToAsync(response.Body);
});
```

`SaveToAsync` keeps the finished file in memory until it has been sent, so it needs more memory than `SaveTo`. If the export fails, nothing has been sent yet.

### Rows straight from a database

On .NET 8 and higher, you can also export an `IAsyncEnumerable`. Each row is written as it comes in, so the rows are never in memory all at once. With Entity Framework Core:

```csharp
var orders = db.Orders.AsNoTracking().AsAsyncEnumerable();

await orders.ToExcel().SaveAsAsync("orders.xlsx");
```

`SaveToAsync` and `ToByteArrayAsync` work too, and all three accept a `CancellationToken`, which is passed on to your query. The query runs each time you save. `AutoSizeColumns` keeps the written rows in memory until the last one is known, so use a fixed `Width` for very large exports.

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

Measured on .NET 10 with an AMD Ryzen 7 9800X3D. See [Benchmarks](docs/Benchmarks.md) for versions, file sizes, stronger compression, and how to run them yourself.

Keep in mind that these libraries have different goals. ExcelGen only creates files from lists of objects. Most of the others can do things that ExcelGen cannot, such as adding images or charts and reading existing files.

## How it works

For each class with `[ExcelClass]`, ExcelGen generates code that reads the properties directly. This is part of what it generates for `Person`:

```csharp
public static void WriteRow(ExcelWorksheet ws, int rowIndex, Person item)
{
    ExcelGenRuntime.SetCellValue(ws, rowIndex, 1, item.Name);
    ExcelGenRuntime.SetCellValue(ws, rowIndex, 2, item.BirthDate);
}
```

Several projects in a solution can use ExcelGen and reference each other. Each model gets its own public `ToExcel` and `AddSheet` extension methods, so models from a referenced project can be exported directly. The generic `AddSheet<T>` method is internal to each project and handles models declared in that project and classes derived from them.

## Good to know

**Your data is read when you save.** `AddSheet` and `ToExcel` only remember your data, which keeps memory use low. This means that:

- Changes to a list after `AddSheet` appear in the file.
- A database query runs while saving, so its connection or `DbContext` must still be open. Pass `query.ToList()` to read the data earlier.
- Saving twice reads the data twice.

**Automatic sizing needs to see all rows first.** With `AutoSizeColumns`, lists and other collections are read twice per save: once to measure the columns and once to write them. Queries are read only once, so their sheet is kept in memory until all columns are measured.

**Some programs may not import the files.** ExcelGen leaves out the optional position of each cell, such as `A1`, which makes files smaller and faster to write. Excel and common .NET and Python libraries read them correctly, but Microsoft Access reportedly does not. We have not tested Access ourselves.

**Null items stop the export.** The error says which item is null. Null *values* are fine and give empty cells.

**A failed export leaves your old file alone.** `SaveAs` replaces an existing file only when the new one is complete.

## Documentation

These pages are also on the [documentation site](https://rverheggen.github.io/ExcelGen/), with search and an API reference:

- [Attributes](docs/Attributes.md): all options and supported property types
- [Column choices](docs/ColumnChoices.md): rename, hide or leave out columns in a single export
- [Nested properties](docs/NestedProperties.md): show values of other objects
- [Formulas](docs/Formulas.md): let Excel calculate columns
- [Column ordering](docs/ColumnOrdering.md)
- [Diagnostics](docs/Diagnostics.md): the errors and warnings, and how they affect generation
- [Benchmarks](docs/Benchmarks.md)

## License

[MIT](https://github.com/RVerheggen/ExcelGen/blob/master/LICENSE)
