# Formulas

Available from version 1.3. A column can have an Excel formula, so its value changes when someone edits the cells it uses:

```csharp
[ExcelClass]
public class OrderLine
{
    [ExcelColumn]
    public decimal Price { get; set; }

    [ExcelColumn]
    public int Quantity { get; set; }

    [ExcelColumn(Formula = "{Price} * {Quantity}", Total = ExcelTotal.Sum)]
    public decimal Amount => Price * Quantity;
}
```

In the second row of the sheet, `Amount` contains `=A2 * B2`.

- **Names in braces are properties**, and stand for their cell in the same row. Use the name from your code, not the text of the header. The property needs `[ExcelColumn]`; it can have a formula itself.
- **The property still gives the value.** It is stored next to the formula, for programs that do not calculate formulas. Totals, automatic widths and conditional styles use it too. Excel calculates the formula when it opens the file, so make sure that both give the same result.
- **`null` gives an empty cell** without a formula.

## Writing formulas

Files always use the English names of functions, commas between arguments, and points in decimals. Excel shows them in the language of the reader.

```csharp
[ExcelColumn(Formula = "IF({Quantity} >= 10, \"bulk\", \"\")")]
public string Label => Quantity >= 10 ? "bulk" : "";

[ExcelColumn(Formula = "ROUND({Price} * 1.21, 2)")]
public decimal PriceWithTax => Math.Round(Price * 1.21m, 2, MidpointRounding.AwayFromZero);

[ExcelColumn(Formula = "SUM({January}:{March})")]
public int FirstQuarter => January + February + March;
```

- Functions that were added after Excel 2007 need a prefix in files, such as `_xlfn.IFS(…)` and `_xlfn.XLOOKUP(…)`. Without it, Excel shows `#NAME?`. To find the right name, use the function in Excel, save the file as `.xlsx` and look in `xl/worksheets/sheet1.xml` inside it, which is a zip file.
- A cell without a value counts as 0 in Excel, also when the property is `null`.
- Text in quotes stays as it is, so `"{Price}"` in quotes is just text.
- Formulas can also use fixed cells, such as `Rates!$B$1`. They do not move along with your data, and ExcelGen does not check whether they exist.

## Mistakes

Excel does not open a file with a formula that it cannot read. ExcelGen therefore checks formulas while you build, and reports mistakes such as a missing parenthesis, `;` between arguments, or a column that uses itself as [`EXCELGEN023`](Diagnostics.md). It also checks the number of arguments of common functions, such as `IF` and `ROUND`.

It does not know every function. A misspelled name shows `#NAME?` in Excel, and a wrong number of arguments for a less common function can make the file unreadable. Open an export in Excel once after you write a new formula.

## Good to know

- Links, and booleans that are shown as numbers, checkboxes or your own texts, cannot have a formula.
- With [column choices](ColumnChoices.md), formulas follow the columns that are left. When a column that a formula needs is removed, only the value remains. **That value can still reveal the removed data**: whoever sees `Amount` and `Quantity` can calculate `Price`. Remove both if that is a problem.
- When a column inside a range such as `{January}:{March}` is removed, the formula no longer includes it, although the stored value does.
