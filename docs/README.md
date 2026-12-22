# ExcelGen

ExcelGen is a C# source generator that produces fast, strongly-typed Excel export code at compile time.

By annotating your model classes with attributes, ExcelGen generates optimized Excel writers with:

- No reflection at runtime
- Strong typing
- Compile-time validation
- Clear diagnostics when configuration is invalid

---

## Features

- Compile-time Excel code generation
- Automatic worksheet and header generation
- Column ordering, number formats, and column widths
- Worksheet font, header color, wrapping, and automatic column sizing
- Column visibility, alignment, and worksheet/column wrap-text overrides
- Compile-time diagnostics for invalid configurations
- Writes .xlsx files directly, without other packages at runtime
- Works with trimming and Native AOT
- Low memory use: rows are written to the file format immediately instead of being kept as objects

---

## Installation

> **Planned:** the package is not published on nuget.org yet. Until then, create it with `dotnet pack src/ExcelGen.Runtime --output artifacts`.

ExcelGen needs the .NET 8 SDK or later, or Visual Studio 2022 version 17.3 or later. Projects can target .NET 8 or later, or anything else that supports .NET Standard 2.0.

```shell
dotnet add package ExcelGen
```

---

## Quick Example

```c#
[ExcelClass(AutoSizeColumns = true, WrapText = WrapText.Wrap)]
public class Person
{
    [ExcelColumn(
        ColumnName = "Full Name",
        Order = 1,
        HorizontalAlignment = ExcelHorizontalAlignment.Left,
        WrapText = WrapText.None)]
    public string Name { get; set; }

    [ExcelColumn(Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }

    [ExcelColumn(Order = 2, IsHidden = true)]
    public decimal Salary { get; set; }
}
var workbook = people.ToExcel();

workbook.SaveAs("people.xlsx");  // to a file
workbook.SaveTo(stream);         // to any writable stream
var bytes = workbook.ToByteArray();
```

---

## How it works

ExcelGen scans your project at compile time for classes marked with [ExcelClass].

For each class, it generates:

- A strongly typed Excel writer
- Column mappings based on [ExcelColumn]
- Validation diagnostics when misconfigured

### Multiple projects

Several projects in a solution can use ExcelGen and reference each other. Each model gets its own public `ToExcel` and `AddSheet` extension methods, so models from a referenced project can be exported directly.

The generic `AddSheet<T>` method is internal to each project and only handles models declared in that project.

---

## Documentation

See:

- [Attributes](Attributes.md)
- [Column ordering](ColumnOrdering.md)
- [Diagnostics](Diagnostics.md)

---

## Diagnostics

ExcelGen reports issues at compile time, including:

- Missing annotated columns
- Invalid header colors
- Unsupported property types
- Duplicate column names
- Invalid or conflicting column orders

See [Diagnostics](Diagnostics.md) for the rule IDs, severities, and generation behavior after validation failures.

---

## License

[MIT](../LICENSE)
