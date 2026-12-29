# Attributes

ExcelGen uses attributes to control how Excel output is generated.

---

## ExcelClassAttribute

Applied to a class or record class to enable Excel generation.

```csharp
[ExcelClass]
public class ReportRow
{
}
```

### Common properties

Property | Status | Description
---------|--------|------------
AutoSizeColumns | Supported | Automatically size columns to their widest header or value
FreezeHeader | Supported | Keep the header row visible while scrolling
AutoFilter | Supported | Add buttons to the header row to filter and sort the rows. `AutoSizeColumns` leaves room for them
FontName | Supported | Set the worksheet font name when explicitly configured
FontSize | Supported | Set a positive worksheet font size when explicitly configured
HeaderBackgroundColor | Supported | Set the header background using `#RRGGBB`; see [Colors](#colors)
HeaderTextColor | Supported | Set the header text color using `#RRGGBB`; see [Colors](#colors)
DateFormat | Supported | Excel format of dates without a time (from version 1.2); see [Default formats](#default-formats)
DateTimeFormat | Supported | Excel format of dates with a time (from version 1.2); see [Default formats](#default-formats)
DecimalFormat | Supported | Excel format of `decimal`, `double` and `float` values (from version 1.2); see [Default formats](#default-formats)
TotalLabel | Supported | Text in the first visible column of the totals row, "Total" by default; see [Totals](#totals)
AllowOrderGaps | Supported | Suppress warnings for gaps in column order
WrapText | Supported | Set to `true` to continue long text on the next line, in every cell

---

## ExcelDefaultsAttribute

Sets defaults for all exports in a project, so you do not have to repeat them on every class. Available from version 1.1. It works in any file of the project, below the `using` lines and above the namespace. A separate `ExcelDefaults.cs` keeps it easy to find:

```csharp
using ExcelGen;

[assembly: ExcelDefaults(
    FontName = "Arial",
    AutoSizeColumns = true,
    HeaderBackgroundColor = "#1F4E79",
    HeaderTextColor = ExcelColors.White)]
```

It has the same settings as `[ExcelClass]`. What a class sets itself goes first:

```csharp
[ExcelClass(AutoSizeColumns = false, HeaderBackgroundColor = null)]
public class LogLine
{
}
```

This class still uses Arial and white header text, but has no automatic sizing and no header background.

- The defaults apply to classes in the same project. Classes from another project follow the defaults of that project. You can [share them](#share-defaults-between-projects).
- They are used while compiling, so they cannot be changed while the program runs.

### Share defaults between projects

Put `ExcelDefaults.cs` in the folder that contains your project folders, and add a file named `Directory.Build.targets` next to it:

```xml
<Project>
  <ItemGroup Condition="'@(PackageReference->WithMetadataValue('Identity', 'ExcelGen'))' != ''">
    <Compile Include="$(MSBuildThisFileDirectory)ExcelDefaults.cs" Link="ExcelDefaults.cs" />
  </ItemGroup>
</Project>
```

Every project below that folder that references the ExcelGen package now uses these defaults. Other projects are left alone. A project that uses the shared file cannot have its own `[assembly: ExcelDefaults]` as well, but its classes can still differ.

---

## ExcelColumnAttribute

Applied to a property to include it as an Excel column.

```csharp
[ExcelColumn]
public string Name { get; set; }
```

### Properties

Property | Status | Description
---------|--------|------------
Name | Supported | Non-empty header text; defaults to the property name when omitted
Path | Supported | Value to show of the object in the property, such as `Address.City` (from version 1.4); see [Nested properties](NestedProperties.md)
Format | Supported | Excel number/date format, instead of the [default formats](#default-formats); empty explicit values produce a warning
Width | Supported | Positive fixed width applied after automatic sizing
Order | Supported | Positive, one-based explicit column position; omit it for implicit ordering
IsHidden | Supported | Hide or explicitly show the entire generated column. Readers can show it again; to leave a column out of the file, see [Column choices](ColumnChoices.md)
HorizontalAlignment | Supported | Set horizontal alignment for the entire generated column
VerticalAlignment | Supported | Set vertical alignment for the entire generated column
TextColor | Supported | Set the text color of the cells below the header using `#RRGGBB`; see [Colors](#colors)
BackgroundColor | Supported | Set the background of the cells below the header using `#RRGGBB`; see [Colors](#colors)
IsLink | Supported | Set to `false` to write a `Uri` as text instead of a [clickable link](#links)
BooleanStyle | Supported | Show a `bool` as `TrueFalse` (default), `Number` or `Checkbox`; see [Booleans](#booleans)
TrueText, FalseText | Supported | Show a `bool` as your own texts; see [Booleans](#booleans)
Total | Supported | Show the `Sum`, `Average`, `Count`, `Min` or `Max` below the data; see [Totals](#totals)
Formula | Supported | Excel formula for the cells below the header, such as `{Price} * {Quantity}`; see [Formulas](Formulas.md)
WrapText | Supported | Set to `true` or `false` to differ from the class; leave it out to follow the class

### Supported property types

Type | In Excel
-----|---------
`string`, `char` | Text
`Guid` | Text, such as `6f9619ff-8b86-d011-b42d-00c04fc964ff`
`bool` | TRUE or FALSE, or [another style](#booleans)
`byte`, `short`, `int`, `long` and their unsigned or signed versions, `float`, `double`, `decimal` | Number. Excel keeps 15 digits
`DateTime` | Date, or date and time when the value has a time
`DateTimeOffset` | Its own date and time, without the offset: `14:00 +02:00` shows as `14:00`
`DateOnly` | Date
`TimeOnly` | Time of day, such as `13:30:00`
`TimeSpan` | Elapsed time as `[h]:mm:ss`, so 26 hours shows as `26:00:00`
Enums | The name of the value, or [your own text](#enum-texts)
`Uri` | [Clickable link](#links)

The nullable versions are supported too, and `null` gives an empty cell. So does a `char` that was never set. Other types produce `EXCELGEN003` and are written as text where Excel has no matching type. To show a value of another object, such as the name of a customer, use a [path](NestedProperties.md).

Excel cannot store time zones. To compare `DateTimeOffset` values with different offsets, convert them to the same one before exporting, for example with `ToUniversalTime`.

Excel cannot show negative times: a negative `TimeSpan` appears as `####`. Export `TotalHours` or `TotalMinutes` as a number if values can be negative.

### Default formats

Available from version 1.2. Set these on `[ExcelClass]`, or on `[ExcelDefaults]` for the whole project:

```csharp
[assembly: ExcelDefaults(
    DateFormat = "dd-MM-yyyy",
    DateTimeFormat = "dd-MM-yyyy HH:mm",
    DecimalFormat = "#,##0.00")]
```

Setting | Used for | Without it
--------|----------|-----------
DateFormat | `DateOnly`, and `DateTime` or `DateTimeOffset` values without a time | The date format of the reader's regional settings
DateTimeFormat | `DateTime` or `DateTimeOffset` values with a time | The date and time format of the reader's regional settings
DecimalFormat | `decimal`, `double` and `float` | As many decimals as the value has

- `Format` on a column goes first, then the class, then the project. Use `null` to go back to normal: `DateFormat = null` on a class, or `Format = null` on a column.
- `DateFormat` is meant for dates only, so hours or seconds in it give the warning `EXCELGEN022`.
- A `DateTime` at exactly midnight counts as a date without a time. If a column should always show the time, set its own `Format`.
- To never show times, give both date settings the same format: `DateFormat = "dd-MM-yyyy", DateTimeFormat = "dd-MM-yyyy"`. The time is still in the cell, but Excel does not show it.
- Whole numbers such as `int` are left out, because `#,##0.00` would show order number 1234 as `1,234.00`. `TimeSpan` and `TimeOnly` keep their own formats.
- Excel shows `####` for numbers with a fixed number of decimals that do not fit, such as `1,234,567.89` in a column of normal width. Use `AutoSizeColumns` or a larger `Width` for large numbers.

### Enum texts

Use the `[Display]` attribute of .NET to show another text than the name of an enum value:

```csharp
using System.ComponentModel.DataAnnotations;

public enum OrderStatus
{
    New,
    [Display(Name = "In progress")] InProgress
}
```

- Only `Name` is used, together with `ResourceType` for translated texts. A resource class must be public.
- Combined `[Flags]` values without a name of their own show the names of the separate values.
- `[Description]` is not used, because it often holds a longer explanation.

### Booleans

Excel shows `bool` values as TRUE and FALSE, in the language of the reader. You can choose something else for each column:

```csharp
[ExcelColumn(BooleanStyle = ExcelBooleanStyle.Number)]        // 1 or 0
public bool IsPaid { get; set; }

[ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)]      // a checkbox that can be clicked
public bool IsPacked { get; set; }

[ExcelColumn(TrueText = "Yes", FalseText = "No")]             // your own texts
public bool IsShipped { get; set; }
```

- Checkboxes need a recent version of Excel, such as Microsoft 365. The cells still contain TRUE or FALSE, which is what other programs show.
- Set both texts. An empty text gives an empty cell, for example `TrueText = "✓", FalseText = ""`.
- `null` always gives an empty cell.

### Colors

Colors are texts in the form `#RRGGBB`. `ExcelColors` has a few common ones.

```csharp
[ExcelClass(HeaderBackgroundColor = "#1F4E79", HeaderTextColor = ExcelColors.White)]
public class Order
{
    [ExcelColumn(TextColor = ExcelColors.Red)]
    public decimal Discount { get; set; }

    [ExcelColumn(BackgroundColor = "#FFF2CC")]
    public string? Notes { get; set; }
}
```

- Column colors do not change the header, and stop at the last row.
- Cells without a value get the background color too.
- [Links](#links) are blue, unless their column has a `TextColor`.

### Conditional styles

`[ExcelStyleWhen]` changes the style of cells for which a `bool` property is true. On a property it applies to that cell, and on the class it applies to the whole row.

```csharp
[ExcelClass]
[ExcelStyleWhen(nameof(IsCancelled), TextColor = "#808080")]
public class Order
{
    [ExcelColumn]
    [ExcelStyleWhen(nameof(IsOverdue), TextColor = "#C00000", Bold = true)]
    public DateTime DueDate { get; set; }

    [ExcelColumn]
    public bool IsPaid { get; set; }

    public bool IsCancelled { get; set; }
    public bool IsOverdue => !IsPaid && DueDate < DateTime.Today;
}
```

- The condition is a public `bool` property of the class or its base classes. It does not need to be a column.
- You can set `TextColor`, `BackgroundColor` and `Bold`. What you leave out keeps the normal look of the column.
- When several styles of a column apply, only the first one is used. The same goes for those of the class.
- When a style of the column and one of the class both apply, they are combined. If both set the same color, the column goes first.
- The style is decided during the export. It does not change when someone edits the file in Excel.

For negative numbers, a number format is often enough: `[ExcelColumn(Format = "0.00;[Red]-0.00")]`.

### Totals

`Total` calculates something for a column and shows it in a row below the data:

```csharp
[ExcelClass]
public class Order
{
    [ExcelColumn]
    public string Customer { get; set; }

    [ExcelColumn(Format = "0.00", Total = ExcelTotal.Sum)]
    public decimal Amount { get; set; }

    [ExcelColumn(Total = ExcelTotal.Average)]
    public int? Rating { get; set; }
}
```

Total | Works on
------|---------
`Sum`, `Average` | Numbers, `TimeSpan`, and `bool` shown as `Number`
`Min`, `Max` | The same, plus dates and times
`Count` | Everything; counts the cells with a value

- The row only appears when at least one column has a `Total` and there is at least one item.
- The first visible column shows "Total", unless it has a total itself. Change the text with `[ExcelClass(TotalLabel = "Totaal")]`.
- The totals are formulas, so they change when someone edits or filters the rows in Excel. The calculated values are also stored, for programs that do not calculate formulas.
- Totals are bold and use the number format and alignment of the column. A `Count` does not use the number format. Colors and conditional styles do not apply.
- A total can be wider than the values above it, and Excel shows `####` when it does not fit. `AutoSizeColumns` makes room for it; otherwise, set a `Width`.

### Links

`Uri` properties with a web address (`http` or `https`) or email address (`mailto`) can be clicked in Excel. To write them as text, use `[ExcelColumn(IsLink = false)]`.

- Other addresses are written as text. This includes relative addresses and local files, because clicking those can be unsafe when the data comes from others.
- Addresses longer than 255 characters are written as text too, because Excel does not support them here.
- Links are stored as a `HYPERLINK` formula, which keeps memory use low. Programs that read the formula instead of its result see `HYPERLINK("https://…")`.

### Records

Annotate properties in the record body as usual. For positional parameters, target the generated property:

```csharp
[ExcelClass]
public record ReportRow([property: ExcelColumn] string Name);
```

### Inheritance

Columns declared on base classes are included, also when the base class lives in another project. The base class does not need `[ExcelClass]`.

- Without an explicit `Order`, base-class columns come before those of the derived class.
- `Order` values share one sequence across the whole hierarchy, so duplicates between base and derived classes are errors.
- An overriding property keeps the position of the base property. It uses its own `[ExcelColumn]` if present, and the base property's otherwise.
- A property hidden with `new` is not exported. Annotate the new property to export that one instead.

### Formatting scope and precedence

Class-level `WrapText` is the worksheet default and applies to headers, data, and cells added later. Column-level wrapping and alignment apply to the entire generated column, including its header and future cells. Number formats apply to the whole column except its header. A column without its own `WrapText` follows the class, and `WrapText = false` switches it off for that column.

An explicit `Width` always wins over `AutoSizeColumns`, and hidden columns keep their width for when they are shown again.

### Default widths

Without `AutoSizeColumns` or `Width`, columns get Excel's normal width. Date and time columns become wider when they need it, because Excel shows `####` for dates that do not fit.

### Automatic sizing

Widths are estimated from built-in character widths, because the exact rendering depends on the font, size and display scaling of the computer that opens the file. The estimate leans towards slightly too wide, since Excel shows `####` for numbers that do not fit. Calibri, Aptos, Arial, Cambria, Consolas, Courier New, Georgia, Segoe UI, Tahoma, Times New Roman, Trebuchet MS and Verdana are tuned; other fonts use an average. Set `Width` when a column needs an exact size.

---

## Notes

- Only properties explicitly marked with [ExcelColumn] are included
- Properties must be public and readable
- If no properties are annotated, ExcelGen reports a diagnostic
- Static properties, indexers, non-public properties, and properties without a public getter are invalid columns.
- Without a sheet name, `ToExcel()` uses the class name, shortened to the 31 characters that Excel allows.
- Assigning zero or a negative `Order` explicitly is invalid. To use implicit ordering, omit `Order` instead of assigning `0` or `-1`.
- Explicit `Width` and `FontSize` values must be greater than zero. The largest `FontSize` is 409.
- Invalid casted alignment or `BooleanStyle` enum values produce `EXCELGEN016`.
- Generic, nested, static, and non-public `[ExcelClass]` types are not supported.
