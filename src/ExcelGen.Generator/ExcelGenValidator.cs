using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExcelGen.Generator.Diagnostics;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelGenValidator
{
    public static bool Validate(
        INamedTypeSymbol type,
        SourceProductionContext context,
        bool hasUniqueGeneratedName)
    {
        var isValid = ValidateModelType(type, context);
        if (!hasUniqueGeneratedName)
        {
            Report(
                context,
                ExcelGenDiagnostics.DuplicateGeneratedTypeName,
                type,
                type.ToDisplayString(),
                ExcelTypeMetadata.GetHintName(type));
            isValid = false;
        }

        ValidateHeaderColor(type, context);
        isValid &= ValidateFontSize(type, context);
        isValid &= ValidateClassFormatting(type, context);

        var annotatedProperties = ExcelTypeMetadata.GetAnnotatedProperties(type);
        isValid &= ValidateColumnProperties(type, annotatedProperties, context);

        var properties = annotatedProperties.Where(ExcelTypeMetadata.IsMappableProperty).ToArray();
        if (properties.Length == 0)
        {
            Report(context, ExcelGenDiagnostics.NoMappableProperties, type, type.ToDisplayString());
            return isValid;
        }

        ValidatePropertyTypes(type, properties, context);
        isValid &= ValidateNullableFormatting(type, properties, context);
        isValid &= ValidateColumnNames(type, properties, context);
        isValid &= ValidateColumnOrders(type, properties, context);
        isValid &= ValidateColumnWidths(type, properties, context);
        isValid &= ValidateColumnFormatting(type, properties, context);
        ValidateEmptyFormats(type, properties, context);
        ValidateOrderGaps(type, properties, context);
        return isValid;
    }

    private static bool ValidateModelType(INamedTypeSymbol type, SourceProductionContext context)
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

        Report(context, ExcelGenDiagnostics.UnsupportedModelType, type, type.ToDisplayString(), reason);
        return false;
    }

    private static bool ValidateColumnProperties(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var isValid = true;
        foreach (var property in properties.Where(static property => !ExcelTypeMetadata.IsMappableProperty(property)))
        {
            context.ReportDiagnostic(Diagnostic.Create(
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

    private static void ValidateHeaderColor(INamedTypeSymbol type, SourceProductionContext context)
    {
        var color = ExcelTypeMetadata.GetClassArgument(type, "HeaderBackgroundColor");
        if (color != null && ExcelTypeMetadata.GetHeaderColor(type) == null)
            Report(context, ExcelGenDiagnostics.InvalidColor, type, color, type.Name);
    }

    private static bool ValidateFontSize(INamedTypeSymbol type, SourceProductionContext context)
    {
        var value = ExcelTypeMetadata.GetClassArgument(type, "FontSize");
        if (value == null ||
            !double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var fontSize) ||
            fontSize > 0)
            return true;

        Report(context, ExcelGenDiagnostics.InvalidFontSize, type, type.Name, value);
        return false;
    }

    private static bool ValidateClassFormatting(INamedTypeSymbol type, SourceProductionContext context)
    {
        var wrapText = ExcelTypeMetadata.GetClassEnumArgument(type, "WrapText");
        if (wrapText is null or 0 or 1)
            return true;

        ReportInvalidFormattingValue(context, type, type, "WrapText", wrapText.Value);
        return false;
    }

    private static void ValidatePropertyTypes(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        foreach (var property in properties.Where(static property => !ExcelTypeMetadata.IsSupportedType(property.Type)))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.UnsupportedPropertyType,
                GetLocation(type, property),
                property.Name,
                type.Name,
                property.Type.ToDisplayString()));
        }
    }

    private static bool ValidateNullableFormatting(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var isValid = true;
        foreach (var property in properties)
        {
            var format = ExcelTypeMetadata.GetColumnFormat(property);
            if (string.IsNullOrWhiteSpace(format) ||
                !ExcelTypeMetadata.IsSupportedType(property.Type) ||
                !ExcelTypeMetadata.TryGetNullableUnderlyingType(property.Type, out var underlyingType) ||
                ExcelTypeMetadata.IsSupportedFormatType(underlyingType!))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.UnsupportedNullableFormat,
                GetLocation(type, property),
                property.Name,
                type.Name,
                format,
                property.Type.ToDisplayString()));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnNames(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var columns = properties.Select(property => new
        {
            Property = property,
            Name = ExcelTypeMetadata.GetColumnName(property)
        }).ToArray();
        var isValid = true;

        foreach (var column in columns.Where(static column => string.IsNullOrWhiteSpace(column.Name)))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.EmptyColumnName,
                GetLocation(type, column.Property),
                column.Property.Name,
                type.Name));
            isValid = false;
        }

        foreach (var duplicate in columns
                     .Where(static column => !string.IsNullOrWhiteSpace(column.Name))
                     .GroupBy(static column => column.Name, StringComparer.OrdinalIgnoreCase)
                     .Where(static group => group.Skip(1).Any()))
        {
            Report(context, ExcelGenDiagnostics.DuplicateColumnName, type, duplicate.Key, type.Name);
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnOrders(
        INamedTypeSymbol type,
        IReadOnlyList<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var columns = properties
            .Select(property => new { Property = property, Order = ExcelTypeMetadata.GetColumnOrder(property) })
            .ToArray();
        var isValid = true;

        foreach (var duplicate in columns
                     .Where(static column => column.Order is >= 1)
                     .GroupBy(static column => column.Order!.Value)
                     .Where(static group => group.Skip(1).Any()))
        {
            Report(context, ExcelGenDiagnostics.InvalidColumnOrder, type, duplicate.Key, type.Name);
            isValid = false;
        }

        foreach (var column in columns.Where(static column => column.Order is <= 0))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.NonPositiveColumnOrder,
                GetLocation(type, column.Property),
                column.Property.Name,
                type.Name,
                column.Order));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnWidths(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var isValid = true;
        foreach (var property in properties)
        {
            var value = ExcelTypeMetadata.GetColumnArgument(property, "Width");
            if (value == null ||
                !double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var width) ||
                width > 0)
                continue;

            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.InvalidColumnWidth,
                GetLocation(type, property),
                property.Name,
                type.Name,
                value));
            isValid = false;
        }

        return isValid;
    }

    private static bool ValidateColumnFormatting(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var isValid = true;
        foreach (var property in properties)
        {
            isValid &= ValidateFormattingValue(
                type,
                property,
                "HorizontalAlignment",
                ExcelTypeMetadata.GetColumnEnumArgument(property, "HorizontalAlignment"),
                0,
                7,
                context);
            isValid &= ValidateFormattingValue(
                type,
                property,
                "VerticalAlignment",
                ExcelTypeMetadata.GetColumnEnumArgument(property, "VerticalAlignment"),
                0,
                4,
                context);
            isValid &= ValidateFormattingValue(
                type,
                property,
                "WrapText",
                ExcelTypeMetadata.GetColumnEnumArgument(property, "WrapText"),
                -1,
                1,
                context);
        }

        return isValid;
    }

    private static bool ValidateFormattingValue(
        INamedTypeSymbol type,
        IPropertySymbol property,
        string propertyName,
        int? value,
        int minimum,
        int maximum,
        SourceProductionContext context)
    {
        if (value == null || value >= minimum && value <= maximum)
            return true;

        ReportInvalidFormattingValue(context, type, property, propertyName, value.Value);
        return false;
    }

    private static void ReportInvalidFormattingValue(
        SourceProductionContext context,
        INamedTypeSymbol type,
        ISymbol target,
        string propertyName,
        int value) =>
        context.ReportDiagnostic(Diagnostic.Create(
            ExcelGenDiagnostics.InvalidFormattingValue,
            GetLocation(type, target),
            propertyName,
            target is IPropertySymbol property ? $"{type.ToDisplayString()}.{property.Name}" : type.ToDisplayString(),
            value));

    private static void ValidateEmptyFormats(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        foreach (var property in properties)
        {
            var format = ExcelTypeMetadata.GetColumnFormat(property);
            if (format != null && string.IsNullOrWhiteSpace(format))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    ExcelGenDiagnostics.EmptyNumberFormat,
                    GetLocation(type, property),
                    property.Name,
                    type.Name));
            }
        }
    }

    private static void ValidateOrderGaps(
        INamedTypeSymbol type,
        IReadOnlyList<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        if (ExcelTypeMetadata.AllowsOrderGaps(type))
            return;

        var orders = properties.Select(ExcelTypeMetadata.GetColumnOrder).ToArray();
        var explicitOrders = orders
            .Where(static order => order is >= 1)
            .Select(static order => order!.Value)
            .OrderBy(static order => order)
            .ToArray();
        var missing = FindMissingOrders(explicitOrders, orders.Count(static order => order == null));

        if (missing.Count > 0)
            Report(context, ExcelGenDiagnostics.ColumnOrderGap, type, type.Name, string.Join(", ", missing));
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
        SourceProductionContext context,
        DiagnosticDescriptor descriptor,
        INamedTypeSymbol type,
        params object[] arguments) =>
        context.ReportDiagnostic(Diagnostic.Create(descriptor, type.Locations.FirstOrDefault(), arguments));
}
