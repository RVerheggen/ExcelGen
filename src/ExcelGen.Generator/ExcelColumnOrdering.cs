using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelColumnOrdering
{
    public static IReadOnlyList<ExcelColumnInfo> GetColumns(INamedTypeSymbol type)
    {
        var properties = ExcelTypeMetadata.GetMappableProperties(type);
        if (properties.Length == 0)
            return Array.Empty<ExcelColumnInfo>();

        var orders = properties.Select(ExcelTypeMetadata.GetColumnOrder).ToArray();
        var maximumOrder = orders.Where(static order => order is >= 1).DefaultIfEmpty(0).Max() ?? 0;
        var result = new ExcelColumnInfo?[Math.Max(properties.Length, maximumOrder)];
        var placed = new bool[properties.Length];

        PlaceExplicitColumns(properties, orders, result, placed);
        FillEmptySlots(properties, orders, result, placed);
        return result.OfType<ExcelColumnInfo>().ToArray();
    }

    public static int GetLastColumnIndex(INamedTypeSymbol type) =>
        GetColumns(type).Select(static column => column.ExcelIndex).DefaultIfEmpty(0).Max();

    private static void PlaceExplicitColumns(
        IReadOnlyList<IPropertySymbol> properties,
        IReadOnlyList<int?> orders,
        IList<ExcelColumnInfo?> result,
        IList<bool> placed)
    {
        for (var index = 0; index < properties.Count; index++)
        {
            var order = orders[index];
            if (order is not >= 1 || result[order.Value - 1] != null)
                continue;

            result[order.Value - 1] = CreateColumn(properties[index], order, index, order.Value);
            placed[index] = true;
        }
    }

    private static void FillEmptySlots(
        IReadOnlyList<IPropertySymbol> properties,
        IReadOnlyList<int?> orders,
        IList<ExcelColumnInfo?> result,
        IReadOnlyList<bool> placed)
    {
        var propertyIndex = 0;
        for (var excelIndex = 0; excelIndex < result.Count && propertyIndex < properties.Count; excelIndex++)
        {
            if (result[excelIndex] != null)
                continue;

            while (propertyIndex < properties.Count && placed[propertyIndex])
                propertyIndex++;

            if (propertyIndex >= properties.Count)
                continue;

            result[excelIndex] = CreateColumn(
                properties[propertyIndex],
                orders[propertyIndex],
                propertyIndex,
                excelIndex + 1);
            propertyIndex++;
        }
    }

    private static ExcelColumnInfo CreateColumn(
        IPropertySymbol property,
        int? explicitOrder,
        int declarationIndex,
        int excelIndex) =>
        new(property, explicitOrder, declarationIndex, excelIndex);
}
