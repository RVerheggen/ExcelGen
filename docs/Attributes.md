# Attributes

ExcelGen uses attributes to control how Excel output is generated.

---

## ExcelClassAttribute

Applied to a class to enable Excel generation.

[ExcelClass]
public class ReportRow
{
}

### Common properties

Property | Description
-------- | -----------
AutoSizeColumns | Automatically size columns to contents
FontName | Default font for the worksheet
FontSize | Default font size
HeaderBackgroundColor | Background color for header row
AllowOrderGaps | Suppress warnings for gaps in column order

---

## ExcelColumnAttribute

Applied to a property to include it as an Excel column.

[ExcelColumn]
public string Name { get; set; }

### Properties

Property | Description
-------- | -----------
ColumnName | Header text (defaults to property name)
Format | Excel number/date format
Width | Fixed column width
Order | Column order (lower = earlier)
IsHidden | Hides the column
HorizontalAlignment | Horizontal alignment
VerticalAlignment | Vertical alignment
WrapText | Override wrap behavior

---

## Notes

- Only properties explicitly marked with [ExcelColumn] are included
- Properties must be public and readable
- If no properties are annotated, ExcelGen reports a diagnostic
