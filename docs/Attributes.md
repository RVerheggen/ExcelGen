# Attributes

ExcelGen uses attributes to control how Excel output is generated.

---

## ExcelClassAttribute

Applied to a class to enable Excel generation.

```csharp
[ExcelClass]
public class ReportRow
{
}
```

### Common properties

Property | Status | Description
---------|--------|------------
AutoSizeColumns | Supported | Automatically size columns to contents
FontName | Supported | Set the worksheet font name when explicitly configured
FontSize | Supported | Set a positive worksheet font size when explicitly configured
HeaderBackgroundColor | Supported | Set the header background using `#RRGGBB`
AllowOrderGaps | Supported | Suppress warnings for gaps in column order
WrapText | Planned | Configure default worksheet wrap behavior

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
ColumnName | Supported | Non-empty header text; defaults to the property name when omitted
Format | Supported | Excel number/date format; empty explicit values produce a warning
Width | Supported | Positive fixed width applied after automatic sizing
Order | Supported | Positive, one-based explicit column position; omit it for implicit ordering
IsHidden | Planned | Hide the generated column
HorizontalAlignment | Planned | Set horizontal cell alignment
VerticalAlignment | Planned | Set vertical cell alignment
WrapText | Planned | Override class-level wrap behavior

### Planned formatting properties

`IsHidden`, `HorizontalAlignment`, `VerticalAlignment`, and both class- and column-level `WrapText` are part of the abstractions for forward compatibility. The current generator does not read them and the runtime does not apply them yet.

---

## Notes

- Only properties explicitly marked with [ExcelColumn] are included
- Properties must be public and readable
- If no properties are annotated, ExcelGen reports a diagnostic
- Static properties, indexers, non-public properties, and properties without a public getter are invalid columns.
- Assigning zero or a negative `Order` explicitly is invalid. To use implicit ordering, omit `Order` instead of assigning `0` or `-1`.
- Explicit `Width` and `FontSize` values must be greater than zero.
- Generic, nested, static, and non-public `[ExcelClass]` types are not supported.
