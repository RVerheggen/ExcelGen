using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Diagnostics;

internal static class ExcelGenDiagnostics
{
    private const string Category = "ExcelGen";

    public static readonly DiagnosticDescriptor NoMappableProperties =
        new("EXCELGEN001",
            "No mappable properties",
            "Type '{0}' has [ExcelClass] but no public readable instance properties annotated with [ExcelColumn]",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidColor =
        new("EXCELGEN002",
            "Invalid color value",
            "Invalid color '{0}' on '{1}'. Expected format '#RRGGBB'.",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedPropertyType =
        new("EXCELGEN003",
            "Unsupported property type",
            "Property '{0}' on '{1}' has unsupported type '{2}'",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateColumnName =
        new("EXCELGEN004",
            "Duplicate column name",
            "Duplicate Excel column name '{0}' on type '{1}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidColumnOrder =
        new("EXCELGEN005",
            "Invalid column order",
            "Duplicate Excel column order '{0}' on type '{1}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NegativeColumnOrder =
        new(
            id: "EXCELGEN006",
            title: "Negative column order",
            messageFormat: "Property '{0}' on type '{1}' has a negative Excel column order ({2}). Order must be >= 0.",
            category: "ExcelGen",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);
    
    public static readonly DiagnosticDescriptor UnsupportedNullableFormat =
        new("EXCELGEN007",
            "Unsupported nullable formatting",
            "Property '{0}' on '{1}' uses unsupported nullable value formatting",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
    
    public static readonly DiagnosticDescriptor ColumnOrderGap =
        new(
            id: "EXCELGEN008",
            title: "Column order gap detected",
            messageFormat:
            "Column order gap detected in type '{0}'. Missing order(s): {1}.",
            category: "ExcelGen",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
}
