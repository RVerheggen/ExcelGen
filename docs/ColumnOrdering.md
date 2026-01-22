# Column Ordering

ExcelGen supports explicit and implicit column ordering.

---

## Explicit ordering

You can explicitly control column order using the Order property.

```c#
[ExcelColumn(Order = 1)]
public string Name { get; set; }

[ExcelColumn(Order = 2)]
public decimal Salary { get; set; }
```

Lower numbers appear earlier.

---

## Implicit ordering

Columns without an explicit Order are placed after all explicitly ordered columns.

Their relative order is determined by their declaration order in the class.

```c#
[ExcelColumn(Order = 1)]
public string Name { get; set; }

[ExcelColumn]
public DateTime BirthDate { get; set; }

[ExcelColumn(Order = 2)]
public decimal Salary { get; set; }
```

Resulting order:

1. Name
2. Salary
3. BirthDate

---

## Invalid configurations

### Duplicate orders

```c#

[ExcelColumn(Order = 1)]
public string A { get; set; }

[ExcelColumn(Order = 1)]
public string B { get; set; }
```

This results in a compile-time error.

---

### Negative orders

```c#
[ExcelColumn(Order = -1)]
public string Name { get; set; }
```

This results in a compile-time error.

---

## Gaps in ordering

```c#
[ExcelColumn(Order = 1)]
public string A { get; set; }

[ExcelColumn(Order = 3)]
public string B { get; set; }
```

This creates a gap at position 2.

By default, ExcelGen emits a warning, as gaps are often unintentional.

---

## Disabling gap warnings

Gap warnings can be disabled per class:

```c#
[ExcelClass(AllowOrderGaps = true)]
public class ReportRow
{
}
```

---

## Summary of rules

1. Explicit orders always come first
2. Implicit columns follow explicit ones
3. Duplicate or negative orders are errors
4. Gaps produce warnings unless explicitly allowed
