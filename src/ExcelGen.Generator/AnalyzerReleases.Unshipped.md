; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

| Rule ID     | Category | Severity | Notes                                             |
|-------------|----------|----------|---------------------------------------------------|
| EXCELGEN001 | ExcelGen | Warning  | [ExcelClass] type has no public readable properties |
| EXCELGEN002 | ExcelGen | Warning  | Invalid color value (expected #RRGGBB)            |
| EXCELGEN003 | ExcelGen | Warning  | Property type is not supported for Excel export   |
| EXCELGEN004 | ExcelGen | Error    | Duplicate Excel column names detected             |
| EXCELGEN005 | ExcelGen | Warning  | Duplicate Excel column order                      |
| EXCELGEN006 | ExcelGen | Warning  | Negative column order is invalid                  |
| EXCELGEN007 | ExcelGen | Warning  | Unsupported nullable value type formatting        |
| EXCELGEN008 | ExcelGen | Warning  | Column order gap detected                         |