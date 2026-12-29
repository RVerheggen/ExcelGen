using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExcelGen.Generator.Diagnostics;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelGenValidator
{
    // Excel cannot open files that exceed these limits.
    private const int MaximumColumns = 16_384;
    private const double MaximumFontSize = 409;
    private static readonly string[] FormatSettings = ["DateFormat", "DateTimeFormat", "DecimalFormat"];

    public static bool Validate(
        INamedTypeSymbol type,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = ValidateModelType(type, diagnostics);
        isValid &= ValidateColor(type, type, ExcelTypeMetadata.GetOwnClassArgument(type, "HeaderBackgroundColor"), diagnostics);
        isValid &= ValidateColor(type, type, ExcelTypeMetadata.GetOwnClassArgument(type, "HeaderTextColor"), diagnostics);
        isValid &= ValidateFontSize(
            type.Locations.FirstOrDefault(),
            type.Name,
            ExcelTypeMetadata.GetOwnClassArgument(type, "FontSize"),
            diagnostics);
        foreach (var setting in FormatSettings)
        {
            isValid &= ValidateNumberFormat(
                type.Locations.FirstOrDefault(),
                setting,
                type.Name,
                ExcelTypeMetadata.GetOwnClassArgument(type, setting),
                diagnostics);
        }

        ValidateDateFormat(type.Locations.FirstOrDefault(), type.Name, ExcelTypeMetadata.GetOwnClassArgument(type, "DateFormat"), diagnostics);

        isValid &= ValidateConditionalStyles(type, type, diagnostics);
        foreach (var property in ExcelTypeMetadata.GetVisibleProperties(type))
            isValid &= ValidateConditionalStyles(type, property, diagnostics);

        var annotatedProperties = ExcelTypeMetadata.GetAnnotatedProperties(type);
        isValid &= ValidateColumnProperties(type, annotatedProperties, diagnostics);

        var sources = annotatedProperties
            .Where(ExcelTypeMetadata.IsMappableProperty)
            .SelectMany(ExcelColumnSource.CreateAll)
            .ToArray();
        if (sources.Length == 0)
        {
            Report(diagnostics, ExcelGenDiagnostics.NoMappableProperties, type, type.ToDisplayString());
            return isValid;
        }

        var hasValidPaths = ValidatePaths(type, sources, diagnostics);
        var columns = sources.Where(static column => column.Problem == null).ToArray();
        isValid &= ValidateColumns(type, columns, diagnostics, out var hasValidOrders);

        // Formulas need columns with a clear name and place.
        if (hasValidPaths && hasValidOrders && columns.Any(static column => ExcelFormula.GetText(column) != null))
            isValid &= ValidateFormulas(type, diagnostics);
        return isValid && hasValidPaths;
    }

    private static bool ValidateColumns(INamedTypeSymbol type, ExcelColumnSource[] columns, ICollection<DiagnosticInfo> diagnostics, out bool hasValidOrders)
    {
        var isValid = true;
        ValidatePropertyTypes(type, columns, diagnostics);
        foreach (var column in columns)
        {
            isValid &= ValidateColor(type, column.Property, ExcelTypeMetadata.GetColumnArgument(column, "TextColor"), diagnostics);
            isValid &= ValidateColor(type, column.Property, ExcelTypeMetadata.GetColumnArgument(column, "BackgroundColor"), diagnostics);
        }

        isValid &= ValidateNullableFormatting(type, columns, diagnostics);
        isValid &= ValidateColumnNames(type, columns, diagnostics);
        hasValidOrders = ValidateColumnOrders(type, columns, diagnostics);
        isValid &= hasValidOrders;
        isValid &= ValidateColumnWidths(type, columns, diagnostics);
        isValid &= ValidateColumnFormatting(type, columns, diagnostics);
        isValid &= ValidateNumberFormats(type, columns, diagnostics);
        isValid &= ValidateBooleanSettings(type, columns, diagnostics);
        isValid &= ValidateLinkSettings(type, columns, diagnostics);
        isValid &= ValidateTotals(type, columns, diagnostics);
        ValidateOrderGaps(type, columns, diagnostics);
        return isValid;
    }

    /// <summary>
    /// Checks the defaults of the project once, instead of for every class that uses them.
    /// </summary>
    public static EquatableArray<DiagnosticInfo> ValidateDefaults(IAssemblySymbol assembly)
    {
        var diagnostics = new List<DiagnosticInfo>();
        if (ExcelTypeMetadata.GetDefaultsAttribute(assembly) is { } defaults)
        {
            const string name = "ExcelDefaults";
            var location = defaults.ApplicationSyntaxReference is { } syntax
                ? Location.Create(syntax.SyntaxTree, syntax.Span)
                : null;
            ValidateColor(location, name, ExcelTypeMetadata.GetNamedArgument(defaults, "HeaderBackgroundColor"), diagnostics);
            ValidateColor(location, name, ExcelTypeMetadata.GetNamedArgument(defaults, "HeaderTextColor"), diagnostics);
            ValidateFontSize(location, name, ExcelTypeMetadata.GetNamedArgument(defaults, "FontSize"), diagnostics);
            foreach (var setting in FormatSettings)
                ValidateNumberFormat(location, setting, name, ExcelTypeMetadata.GetNamedArgument(defaults, setting), diagnostics);
            ValidateDateFormat(location, name, ExcelTypeMetadata.GetNamedArgument(defaults, "DateFormat"), diagnostics);
        }

        return new EquatableArray<DiagnosticInfo>(diagnostics);
    }

    private static bool ValidateModelType(INamedTypeSymbol type, ICollection<DiagnosticInfo> diagnostics)
    {
        var reason = type switch
        {
            { IsStatic: true } => "static types cannot be used as item types",
            { DeclaredAccessibility: not Accessibility.Public } => "the type is not public",
            { Arity: > 0 } => "generic types are not supported",
            { ContainingType: not null } => "nested types are not supported",
            _ => null
        };

        if (reason == null)
            return true;

        Report(diagnostics, ExcelGenDiagnostics.UnsupportedModelType, type, type.ToDisplayString(), reason);
        return false;
    }

    private static bool ValidateColumnProperties(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var property in properties.Where(static property => !ExcelTypeMetadata.IsMappableProperty(property)))
        {
            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidColumnProperty,
                GetLocation(type, property),
                property.Name,
                type.Name,
                GetInvalidPropertyReason(property)));
            isValid = false;
        }

        return isValid;
    }

    private static string GetInvalidPropertyReason(IPropertySymbol property) =>
        property switch
        {
            { IsStatic: true } => "it is static",
            { Parameters.Length: > 0 } => "it is an indexer",
            { DeclaredAccessibility: not Accessibility.Public } => "it is not public",
            { GetMethod: null } => "it has no getter",
            _ => "its getter is not public"
        };

    private static bool ValidateConditionalStyles(
        INamedTypeSymbol type,
        ISymbol target,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var attribute in ExcelConditionalStyle.GetAttributes(target))
        {
            isValid &= ValidateColor(type, target, ExcelTypeMetadata.GetNamedArgument(attribute, "TextColor"), diagnostics);
            isValid &= ValidateColor(type, target, ExcelTypeMetadata.GetNamedArgument(attribute, "BackgroundColor"), diagnostics);
            if (ExcelConditionalStyle.GetProblem(type, target, attribute) is not { } problem)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidConditionalStyle,
                GetLocation(type, target),
                ExcelConditionalStyle.GetCondition(attribute),
                GetName(type, target),
                problem));
            isValid = false;
        }

        return isValid;
    }

    private static string GetName(INamedTypeSymbol type, ISymbol target) =>
        target is IPropertySymbol ? $"{type.Name}.{target.Name}" : type.Name;

    private static bool ValidateColor(
        INamedTypeSymbol type,
        ISymbol target,
        string? color,
        ICollection<DiagnosticInfo> diagnostics) =>
        ValidateColor(GetLocation(type, target), GetName(type, target), color, diagnostics);

    private static bool ValidateColor(
        Location? location,
        string name,
        string? color,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (color == null || ExcelTypeMetadata.ParseColor(color) != null)
            return true;

        diagnostics.Add(DiagnosticInfo.Create(ExcelGenDiagnostics.InvalidColor, location, color, name));
        return false;
    }

    private static bool ValidateFontSize(
        Location? location,
        string name,
        string? value,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (value == null ||
            !double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var fontSize) ||
            fontSize is > 0 and <= MaximumFontSize)
            return true;

        diagnostics.Add(DiagnosticInfo.Create(ExcelGenDiagnostics.InvalidFontSize, location, name, value));
        return false;
    }

    private static bool ValidatePaths(INamedTypeSymbol type, IReadOnlyCollection<ExcelColumnSource> columns, ICollection<DiagnosticInfo> diagnostics)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var isValid = true;
        foreach (var column in columns)
        {
            var problem = column.Problem;
            if (problem == null && !names.Add(column.Name))
            {
                problem = column.Path == null && columns.Any(other => other.Path == null && other != column && SymbolEqualityComparer.Default.Equals(other.Property, column.Property))
                    ? "several columns of one property each need their own Path"
                    : $"there is already a column called '{column.Name}'";
            }

            if (problem == null)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidPath,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                problem));
            isValid = false;
        }

        return isValid;
    }

    private static void ValidatePropertyTypes(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        foreach (var column in columns.Where(static column => !ExcelTypeMetadata.IsSupportedType(column.Type)))
        {
            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.UnsupportedPropertyType,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                column.Type.ToDisplayString()));
        }
    }

    private static bool ValidateNullableFormatting(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            var format = ExcelTypeMetadata.GetColumnFormat(column);
            if (string.IsNullOrWhiteSpace(format) ||
                !ExcelTypeMetadata.IsSupportedType(column.Type) ||
                !ExcelTypeMetadata.TryGetNullableUnderlyingType(column.Type, out var underlyingType) ||
                ExcelTypeMetadata.IsSupportedFormatType(underlyingType!) ||
                ExcelBooleanModel.Create(column) is { Style: ExcelBooleanStyle.Number })
            {
                continue;
            }

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.UnsupportedNullableFormat,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                format,
                column.Type.ToDisplayString()));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnNames(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> sources,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var columns = sources.Select(column => new
        {
            Source = column,
            Name = ExcelTypeMetadata.GetColumnName(column)
        }).ToArray();
        var isValid = true;

        foreach (var column in columns.Where(static column => string.IsNullOrWhiteSpace(column.Name)))
        {
            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.EmptyColumnName,
                GetLocation(type, column.Source.Property),
                column.Source.DisplayName,
                type.Name));
            isValid = false;
        }

        foreach (var duplicate in columns
                     .Where(static column => !string.IsNullOrWhiteSpace(column.Name))
                     .GroupBy(static column => column.Name, StringComparer.OrdinalIgnoreCase)
                     .Where(static group => group.Skip(1).Any()))
        {
            Report(diagnostics, ExcelGenDiagnostics.DuplicateColumnName, type, duplicate.Key, type.Name);
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnOrders(
        INamedTypeSymbol type,
        IReadOnlyList<ExcelColumnSource> sources,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var columns = sources
            .Select(column => new { Source = column, Order = ExcelTypeMetadata.GetColumnOrder(column) })
            .ToArray();
        var isValid = true;

        foreach (var duplicate in columns
                     .Where(static column => column.Order is >= 1)
                     .GroupBy(static column => column.Order!.Value)
                     .Where(static group => group.Skip(1).Any()))
        {
            Report(diagnostics, ExcelGenDiagnostics.InvalidColumnOrder, type, duplicate.Key, type.Name);
            isValid = false;
        }

        foreach (var column in columns.Where(static column => column.Order is <= 0 or > MaximumColumns))
        {
            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.ColumnOrderOutOfRange,
                GetLocation(type, column.Source.Property),
                column.Source.DisplayName,
                type.Name,
                column.Order));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnWidths(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            var value = ExcelTypeMetadata.GetColumnArgument(column, "Width");
            if (value == null ||
                !double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var width) ||
                width > 0)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidColumnWidth,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                value));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnFormatting(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            isValid &= ValidateFormattingValue(
                type,
                column,
                "HorizontalAlignment",
                ExcelTypeMetadata.GetColumnEnumArgument(column, "HorizontalAlignment"),
                0,
                7,
                diagnostics);
            isValid &= ValidateFormattingValue(
                type,
                column,
                "VerticalAlignment",
                ExcelTypeMetadata.GetColumnEnumArgument(column, "VerticalAlignment"),
                0,
                4,
                diagnostics);
            isValid &= ValidateFormattingValue(
                type,
                column,
                "BooleanStyle",
                ExcelTypeMetadata.GetColumnEnumArgument(column, "BooleanStyle"),
                0,
                2,
                diagnostics);
        }

        return isValid;
    }

    private static bool ValidateFormattingValue(
        INamedTypeSymbol type,
        ExcelColumnSource column,
        string propertyName,
        int? value,
        int minimum,
        int maximum,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (value == null || value >= minimum && value <= maximum)
            return true;

        ReportInvalidFormattingValue(diagnostics, type, column, propertyName, value.Value);
        return false;
    }

    private static void ReportInvalidFormattingValue(
        ICollection<DiagnosticInfo> diagnostics,
        INamedTypeSymbol type,
        ExcelColumnSource column,
        string propertyName,
        int value) =>
        diagnostics.Add(DiagnosticInfo.Create(
            ExcelGenDiagnostics.InvalidFormattingValue,
            GetLocation(type, column.Property),
            propertyName,
            $"{type.ToDisplayString()}.{column.DisplayName}",
            value));

    private static bool ValidateNumberFormats(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            isValid &= ValidateNumberFormat(
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                ExcelTypeMetadata.GetColumnFormat(column),
                diagnostics);
        }

        return isValid;
    }

    private static bool ValidateNumberFormat(
        Location? location,
        string name,
        string ownerName,
        string? format,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (format == null)
            return true;

        if (string.IsNullOrWhiteSpace(format))
        {
            diagnostics.Add(DiagnosticInfo.Create(ExcelGenDiagnostics.EmptyNumberFormat, location, name, ownerName));
            return true;
        }

        if (GetNumberFormatProblem(format) is not { } problem)
            return true;

        diagnostics.Add(DiagnosticInfo.Create(
            ExcelGenDiagnostics.InvalidNumberFormat,
            location,
            name,
            ownerName,
            format,
            problem));
        return false;
    }

    private static void ValidateDateFormat(
        Location? location,
        string ownerName,
        string? format,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (format != null && GetNumberFormatProblem(format) == null && HasTimePart(format))
            diagnostics.Add(DiagnosticInfo.Create(ExcelGenDiagnostics.TimeInDateFormat, location, ownerName, format));
    }

    // Looks for hours and seconds, because an "m" can also be a month. Expects a format without unclosed parts.
    private static bool HasTimePart(string format)
    {
        for (var index = 0; index < format.Length; index++)
        {
            switch (format[index])
            {
                case '"':
                    index = format.IndexOf('"', index + 1);
                    break;
                case '[':
                    // Holds elapsed time, such as [h], or something else, such as a color or language.
                    var end = format.IndexOf(']', index + 1);
                    if (format.Substring(index + 1, end - index - 1).Trim('h', 'H', 'm', 'M', 's', 'S').Length == 0)
                        return true;
                    index = end;
                    break;
                case '\\' or '_' or '*':
                    index++;
                    break;
                case 'h' or 'H' or 's' or 'S':
                    return true;
            }
        }

        return false;
    }

    // Only finds mistakes that are certain to be wrong, because Excel does not document its exact rules.
    private static string? GetNumberFormatProblem(string format)
    {
        for (var index = 0; index < format.Length; index++)
        {
            switch (format[index])
            {
                case '"':
                    index = format.IndexOf('"', index + 1);
                    if (index < 0)
                        return "a quote is not closed";
                    break;
                case '[':
                    index = format.IndexOf(']', index + 1);
                    if (index < 0)
                        return "a bracket is not closed";
                    break;
                case '\\' or '_' or '*':
                    index++;
                    if (index == format.Length)
                        return $"nothing follows the last '{format[index - 1]}'";
                    break;
            }
        }

        return null;
    }

    private static bool ValidateBooleanSettings(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            if (GetBooleanProblem(column) is not { } problem)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidBooleanSetting,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                problem));
            isValid = false;
        }

        return isValid;
    }

    private static string? GetBooleanProblem(ExcelColumnSource column)
    {
        var style = ExcelTypeMetadata.GetColumnEnumArgument(column, "BooleanStyle");
        var hasTrueText = ExcelTypeMetadata.GetColumnArgument(column, "TrueText") != null;
        var hasFalseText = ExcelTypeMetadata.GetColumnArgument(column, "FalseText") != null;
        if (style == null && !hasTrueText && !hasFalseText)
            return null;

        if (!ExcelTypeMetadata.IsBoolean(column.Type))
            return "BooleanStyle, TrueText and FalseText only work on bool properties";
        if ((hasTrueText || hasFalseText) && style is not (null or 0))
            return "TrueText and FalseText cannot be combined with another BooleanStyle";
        return hasTrueText == hasFalseText
            ? null
            : "TrueText and FalseText must both be set; use an empty text for an empty cell";
    }

    private static bool ValidateLinkSettings(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            if (ExcelTypeMetadata.GetColumnArgument(column, "IsLink") == null || ExcelTypeMetadata.IsUri(column.Type))
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidLinkSetting,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateTotals(
        INamedTypeSymbol type,
        IEnumerable<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var column in columns)
        {
            var total = ExcelTypeMetadata.GetColumnTotal(column);
            if (GetTotalProblem(column, total) is not { } problem)
                continue;

            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidTotal,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                total.ToString(),
                problem));
            isValid = false;
        }

        return isValid;
    }

    private static string? GetTotalProblem(ExcelColumnSource column, ExcelTotal total)
    {
        if (total is ExcelTotal.None or ExcelTotal.Count)
            return null;
        if (total is < ExcelTotal.None or > ExcelTotal.Max)
            return "this value does not exist";

        var dateType = ExcelTypeMetadata.GetDateType(column.Type);
        if (dateType == ExcelDateType.TimeSpan ||
            ExcelTypeMetadata.IsNumber(column.Type) ||
            ExcelBooleanModel.Create(column) is { Style: ExcelBooleanStyle.Number })
        {
            return null;
        }

        if (total is ExcelTotal.Min or ExcelTotal.Max)
            return dateType == ExcelDateType.None ? "it only works on numbers, dates and times" : null;

        return ExcelTypeMetadata.IsBoolean(column.Type)
            ? "a bool also needs BooleanStyle = ExcelBooleanStyle.Number"
            : "it only works on numbers and TimeSpan";
    }

    private static bool ValidateFormulas(INamedTypeSymbol type, ICollection<DiagnosticInfo> diagnostics)
    {
        var isValid = true;
        foreach (var (column, problem) in ExcelFormulaValidator.GetProblems(type))
        {
            diagnostics.Add(DiagnosticInfo.Create(
                ExcelGenDiagnostics.InvalidFormula,
                GetLocation(type, column.Property),
                column.DisplayName,
                type.Name,
                problem));
            isValid = false;
        }

        return isValid;
    }

    private static void ValidateOrderGaps(
        INamedTypeSymbol type,
        IReadOnlyList<ExcelColumnSource> columns,
        ICollection<DiagnosticInfo> diagnostics)
    {
        if (ExcelTypeMetadata.AllowsOrderGaps(type))
            return;

        var orders = columns.Select(ExcelTypeMetadata.GetColumnOrder).ToArray();
        var explicitOrders = orders
            .Where(static order => order is >= 1 and <= MaximumColumns)
            .Select(static order => order!.Value)
            .OrderBy(static order => order)
            .ToArray();
        var missing = FindMissingOrders(explicitOrders, orders.Count(static order => order == null));

        if (missing.Count > 0)
            Report(diagnostics, ExcelGenDiagnostics.ColumnOrderGap, type, type.Name, string.Join(", ", missing));
    }

    private static List<int> FindMissingOrders(IReadOnlyList<int> explicitOrders, int implicitCount)
    {
        var missing = new List<int>();
        for (var index = 0; index < explicitOrders.Count - 1; index++)
        {
            var current = explicitOrders[index];
            var gapSize = explicitOrders[index + 1] - current - 1;
            var filled = Math.Min(Math.Max(gapSize, 0), implicitCount);
            implicitCount -= filled;

            for (var gapIndex = filled; gapIndex < gapSize; gapIndex++)
                missing.Add(current + 1 + gapIndex);
        }

        return missing;
    }

    // Roslyn rejects source locations from other compilations, so a property inherited from another
    // project is reported on the model type instead.
    private static Location? GetLocation(INamedTypeSymbol type, ISymbol target) =>
        SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, type.ContainingAssembly)
            ? target.Locations.FirstOrDefault()
            : type.Locations.FirstOrDefault();

    private static void Report(
        ICollection<DiagnosticInfo> diagnostics,
        DiagnosticDescriptor descriptor,
        INamedTypeSymbol type,
        params object[] arguments) =>
        diagnostics.Add(DiagnosticInfo.Create(descriptor, type.Locations.FirstOrDefault(), arguments));
}
