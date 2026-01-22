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
- Column ordering and formatting
- Compile-time diagnostics for invalid configurations
- No runtime dependency on Roslyn

---

## Installation

dotnet add package ExcelGen

---

## Quick Example

```c#
[ExcelClass(AutoSizeColumns = true)]
public class Person
{
    [ExcelColumn(ColumnName = "Full Name", Order = 1)]
    public string Name { get; set; }

    [ExcelColumn(Format = "dd-MM-yyyy")]
    public DateTime BirthDate { get; set; }

    [ExcelColumn(Order = 2)]
    public decimal Salary { get; set; }
}
var workbook = people.ToExcel();
```

---

## How it works

ExcelGen scans your project at compile time for classes marked with [ExcelClass].

For each class, it generates:

- A strongly typed Excel writer
- Column mappings based on [ExcelColumn]
- Validation diagnostics when misconfigured

---

## Documentation

See:

- docs/Attributes.md
- docs/ColumnOrdering.md

---

## Diagnostics

ExcelGen reports issues at compile time, including:

- Unsupported property types
- Duplicate column names
- Invalid or conflicting column orders

---

## License

MIT
