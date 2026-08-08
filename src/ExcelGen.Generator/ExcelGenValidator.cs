using System;
using System.Collections.Generic;
using System.Linq;
using ExcelGen.Generator.Diagnostics;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelGenValidator
{
    public static void Validate(INamedTypeSymbol type, SourceProductionContext context)
    {
        ValidateHeaderColor(type, context);

        var properties = ExcelTypeMetadata.GetMappableProperties(type);
        if (properties.Length == 0)
        {
            Report(context, ExcelGenDiagnostics.NoMappableProperties, type, type.ToDisplayString());
            return;
        }

        ValidatePropertyTypes(type, properties, context);
        ValidateColumnNames(type, properties, context);
        ValidateColumnOrders(type, properties, context);
        ValidateOrderGaps(type, properties, context);
    }

    private static void ValidateHeaderColor(INamedTypeSymbol type, SourceProductionContext context)
    {
        var color = ExcelTypeMetadata.GetClassArgument(type, "HeaderBackgroundColor");
        if (color != null && ExcelTypeMetadata.GetHeaderColor(type) == null)
            Report(context, ExcelGenDiagnostics.InvalidColor, type, color, type.Name);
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
                property.Locations.FirstOrDefault(),
                property.Name,
                type.Name,
                property.Type.ToDisplayString()));
        }
    }

    private static void ValidateColumnNames(
        INamedTypeSymbol type,
        IEnumerable<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var duplicates = properties
            .Select(ExcelTypeMetadata.GetColumnName)
            .GroupBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .Where(static group => group.Skip(1).Any());

        foreach (var duplicate in duplicates)
            Report(context, ExcelGenDiagnostics.DuplicateColumnName, type, duplicate.Key, type.Name);
    }

    private static void ValidateColumnOrders(
        INamedTypeSymbol type,
        IReadOnlyList<IPropertySymbol> properties,
        SourceProductionContext context)
    {
        var columns = properties
            .Select(property => new { Property = property, Order = ExcelTypeMetadata.GetColumnOrder(property) })
            .ToArray();

        foreach (var duplicate in columns
                     .Where(static column => column.Order is >= 0)
                     .GroupBy(static column => column.Order!.Value)
                     .Where(static group => group.Skip(1).Any()))
        {
            Report(context, ExcelGenDiagnostics.InvalidColumnOrder, type, duplicate.Key, type.Name);
        }

        foreach (var column in columns.Where(static column => column.Order is < 0))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                ExcelGenDiagnostics.NegativeColumnOrder,
                column.Property.Locations.FirstOrDefault(),
                column.Property.Name,
                type.Name,
                column.Order));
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
            .Where(static order => order is >= 0)
            .Select(static order => order!.Value)
            .OrderBy(static order => order)
            .ToArray();
        var missing = FindMissingOrders(explicitOrders, orders.Count(static order => order == null));

        if (missing.Count > 0)
        {
            Report(
                context,
                ExcelGenDiagnostics.ColumnOrderGap,
                type,
                type.Name,
                string.Join(", ", missing));
        }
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

    private static void Report(
        SourceProductionContext context,
        DiagnosticDescriptor descriptor,
        INamedTypeSymbol type,
        params object[] arguments) =>
        context.ReportDiagnostic(Diagnostic.Create(
            descriptor,
            type.Locations.FirstOrDefault(),
            arguments));
}
