using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Diagnostics;

internal static class ExcelGenDiagnostics
{
    private const string Category = "ExcelGen";

    // Each diagnostic has its own anchor on this page.
    private const string HelpPage = "https://github.com/RVerheggen/ExcelGen/blob/master/docs/Diagnostics.md#";

    public static readonly DiagnosticDescriptor NoMappableProperties =
        new("EXCELGEN001",
            "No mappable properties",
            "Type '{0}' has [ExcelClass] but no public readable instance properties annotated with [ExcelColumn]",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen001");

    public static readonly DiagnosticDescriptor InvalidColor =
        new("EXCELGEN002",
            "Invalid color value",
            "Invalid color '{0}' on '{1}'. Expected format '#RRGGBB'.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen002");

    public static readonly DiagnosticDescriptor UnsupportedPropertyType =
        new("EXCELGEN003",
            "Unsupported property type",
            "Property '{0}' on '{1}' has unsupported type '{2}'",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen003");

    public static readonly DiagnosticDescriptor DuplicateColumnName =
        new("EXCELGEN004",
            "Duplicate column name",
            "Duplicate Excel column name '{0}' on type '{1}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen004");

    public static readonly DiagnosticDescriptor InvalidColumnOrder =
        new("EXCELGEN005",
            "Invalid column order",
            "Duplicate Excel column order '{0}' on type '{1}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen005");

    public static readonly DiagnosticDescriptor ColumnOrderOutOfRange =
        new(
            id: "EXCELGEN006",
            title: "Column order out of range",
            messageFormat: "Property '{0}' on type '{1}' has Excel column order '{2}'. Explicit order must be between 1 and 16384.",
            category: "ExcelGen",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen006");
    
    public static readonly DiagnosticDescriptor UnsupportedNullableFormat =
        new("EXCELGEN007",
            "Unsupported nullable formatting",
            "Property '{0}' on '{1}' cannot apply format '{2}' to nullable type '{3}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen007");
    
    public static readonly DiagnosticDescriptor ColumnOrderGap =
        new(
            id: "EXCELGEN008",
            title: "Column order gap detected",
            messageFormat:
            "Column order gap detected in type '{0}'. Missing order(s): {1}.",
            category: "ExcelGen",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen008");

    public static readonly DiagnosticDescriptor InvalidColumnWidth =
        new("EXCELGEN009",
            "Invalid column width",
            "Property '{0}' on type '{1}' has width '{2}'. Explicit width must be greater than 0.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen009");

    public static readonly DiagnosticDescriptor InvalidFontSize =
        new("EXCELGEN010",
            "Invalid font size",
            "'{0}' has font size '{1}'. Explicit font size must be greater than 0 and at most 409.",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen010");

    public static readonly DiagnosticDescriptor EmptyColumnName =
        new("EXCELGEN011",
            "Empty column name",
            "Property '{0}' on type '{1}' has an empty Excel column name",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen011");

    public static readonly DiagnosticDescriptor EmptyNumberFormat =
        new("EXCELGEN012",
            "Empty number format",
            "'{0}' on '{1}' has an empty Excel number format",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen012");

    public static readonly DiagnosticDescriptor InvalidColumnProperty =
        new("EXCELGEN013",
            "Invalid Excel column property",
            "Property '{0}' on type '{1}' cannot be an Excel column because {2}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen013");

    public static readonly DiagnosticDescriptor UnsupportedModelType =
        new("EXCELGEN014",
            "Unsupported Excel model type",
            "Type '{0}' cannot be used with [ExcelClass] because {1}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen014");

    public static readonly DiagnosticDescriptor DuplicateGeneratedTypeName =
        new("EXCELGEN015",
            "Duplicate generated type name",
            "Type '{0}' conflicts with another [ExcelClass] type using generated name '{1}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen015");

    public static readonly DiagnosticDescriptor InvalidFormattingValue =
        new("EXCELGEN016",
            "Invalid formatting value",
            "Formatting property '{0}' on '{1}' has unsupported value '{2}'",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen016");

    public static readonly DiagnosticDescriptor InvalidNumberFormat =
        new("EXCELGEN017",
            "Invalid number format",
            "'{0}' on '{1}' has number format '{2}', which Excel cannot read because {3}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen017");

    public static readonly DiagnosticDescriptor InvalidBooleanSetting =
        new("EXCELGEN018",
            "Invalid boolean setting",
            "Property '{0}' on type '{1}' has an invalid boolean setting: {2}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen018");

    public static readonly DiagnosticDescriptor InvalidConditionalStyle =
        new("EXCELGEN019",
            "Invalid conditional style",
            "[ExcelStyleWhen] with condition '{0}' on '{1}' cannot be used: {2}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen019");

    public static readonly DiagnosticDescriptor InvalidTotal =
        new("EXCELGEN020",
            "Invalid total",
            "Property '{0}' on type '{1}' cannot have total '{2}': {3}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen020");

    public static readonly DiagnosticDescriptor InvalidLinkSetting =
        new("EXCELGEN021",
            "Invalid link setting",
            "Property '{0}' on type '{1}' sets IsLink, which only works on Uri properties",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen021");

    public static readonly DiagnosticDescriptor TimeInDateFormat =
        new("EXCELGEN022",
            "Date format shows a time",
            "'DateFormat' on '{0}' has format '{1}', which shows 00:00 because it is only used for dates without a time; use DateTimeFormat for dates with a time",
            Category,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen022");

    public static readonly DiagnosticDescriptor InvalidFormula =
        new("EXCELGEN023",
            "Invalid formula",
            "Property '{0}' on type '{1}' has a formula that cannot be used: {2}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen023");

    public static readonly DiagnosticDescriptor InvalidPath =
        new("EXCELGEN024",
            "Invalid path",
            "Column '{0}' on type '{1}' cannot be used: {2}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpPage + "excelgen024");
}
