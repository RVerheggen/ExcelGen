# Column Ordering

ExcelGen supports explicit and implicit column ordering.

---

## Explicit positioning

You can explicitly control the one-based Excel column position using the `Order` property.

```c#
[ExcelColumn(Order = 1)]
public string Name { get; set; }

[ExcelColumn(Order = 2)]
public decimal Salary { get; set; }
```

Positive values reserve that exact position. Duplicate and negative explicit values are errors.

---

## Implicit ordering

Columns without an explicit `Order` fill the lowest unreserved positions from left to right.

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

If the explicit positions were `1` and `3`, the implicit column would fill position `2`.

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
Implicit columns fill gaps before a warning is calculated; only gaps left unfilled produce `EXCELGEN008`.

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

1. Positive explicit orders reserve exact, one-based positions
2. Implicit columns fill free positions in declaration order
3. Duplicate or negative explicit orders are errors
4. Unfilled gaps produce warnings unless explicitly allowed

> **Known validation gap:** explicitly assigning `Order = 0` currently behaves like an implicit column. A future diagnostic should reject it so explicit values are consistently one-based.
