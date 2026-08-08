# Diagnostics

ExcelGen reports configuration problems during source generation.

## Active diagnostics

ID | Severity | Meaning
---|----------|--------
EXCELGEN001 | Warning | An `[ExcelClass]` type has no public, readable instance properties annotated with `[ExcelColumn]`
EXCELGEN002 | Warning | `HeaderBackgroundColor` is not a valid `#RRGGBB` value
EXCELGEN003 | Warning | An annotated property type is not supported
EXCELGEN004 | Error | Two annotated properties resolve to the same column name, ignoring case
EXCELGEN005 | Error | Two annotated properties use the same explicit order
EXCELGEN006 | Error | An explicit column order is negative
EXCELGEN008 | Warning | Explicit ordering leaves gaps that implicit columns cannot fill

## Reserved diagnostic

`EXCELGEN007` is reserved for unsupported nullable formatting. Nullable primitive, enum, decimal, and `DateTime` values currently use the same formatting path as their non-nullable equivalents, so this diagnostic is not emitted yet.

## Potential future diagnostics

The following configurations are not fully validated yet:

- `Order = 0`, which should be rejected because Excel positions are one-based.
- Non-positive explicit `Width` and `FontSize` values.
- Empty explicit column names or number formats.
- `[ExcelColumn]` on static, indexed, non-public, or non-publicly-readable properties. These are currently ignored, which can hide mistakes when another valid column exists.
- Generic, nested, or non-public `[ExcelClass]` types that cannot be represented safely by the current public generated extension API.
- Multiple annotated types with the same simple name, which currently compete for the same generated hint and mapper names.

These are candidates for dedicated diagnostics rather than promises of current behavior.
