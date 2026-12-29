; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 1.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXCELGEN001 | ExcelGen | Warning | [ExcelClass] type has no public readable annotated properties
EXCELGEN002 | ExcelGen | Error | Invalid color value (expected #RRGGBB)
EXCELGEN003 | ExcelGen | Warning | Property type is not supported for Excel export
EXCELGEN004 | ExcelGen | Error | Duplicate Excel column names detected
EXCELGEN005 | ExcelGen | Error | Duplicate Excel column order
EXCELGEN006 | ExcelGen | Error | Explicit column order must be between 1 and 16384
EXCELGEN007 | ExcelGen | Error | Unsupported nullable value type formatting
EXCELGEN008 | ExcelGen | Warning | Column order gap detected
EXCELGEN009 | ExcelGen | Error | Explicit column width must be greater than zero
EXCELGEN010 | ExcelGen | Error | Explicit worksheet font size must be greater than zero and at most 409
EXCELGEN011 | ExcelGen | Error | Explicit column name cannot be empty
EXCELGEN012 | ExcelGen | Warning | Explicit number format is empty
EXCELGEN013 | ExcelGen | Error | Annotated property cannot be mapped
EXCELGEN014 | ExcelGen | Error | Annotated model type cannot be generated safely
EXCELGEN015 | ExcelGen | Error | Annotated model types have colliding generated names
EXCELGEN016 | ExcelGen | Error | Formatting option has an unsupported enum value
EXCELGEN017 | ExcelGen | Error | Excel cannot read the number format
EXCELGEN018 | ExcelGen | Error | Boolean settings are incomplete, conflicting or on another type
EXCELGEN019 | ExcelGen | Error | Conditional style has no usable condition or sets nothing
EXCELGEN020 | ExcelGen | Error | Total does not work for the property type
EXCELGEN021 | ExcelGen | Error | IsLink is set on a property that is not a Uri

## Release 1.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXCELGEN022 | ExcelGen | Warning | DateFormat shows a time

## Release 1.3.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXCELGEN023 | ExcelGen | Error | Formula cannot be used

## Release 1.4.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXCELGEN024 | ExcelGen | Error | Path of a column cannot be used
