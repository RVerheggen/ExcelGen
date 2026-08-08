; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
EXCELGEN001 | ExcelGen | Warning | [ExcelClass] type has no public readable annotated properties
EXCELGEN002 | ExcelGen | Warning | Invalid color value (expected #RRGGBB)
EXCELGEN003 | ExcelGen | Warning | Property type is not supported for Excel export
EXCELGEN004 | ExcelGen | Error | Duplicate Excel column names detected
EXCELGEN005 | ExcelGen | Error | Duplicate Excel column order
EXCELGEN006 | ExcelGen | Error | Negative column order is invalid
EXCELGEN007 | ExcelGen | Warning | Reserved for unsupported nullable value type formatting; not emitted yet
EXCELGEN008 | ExcelGen | Warning | Column order gap detected
