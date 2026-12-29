using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelColumnOrdering
{
    public static IReadOnlyList<ExcelColumnInfo> GetColumns(INamedTypeSymbol type)
    {
        var columns = ExcelColumnSource.GetAll(type);
        if (columns.Length == 0)
            return Array.Empty<ExcelColumnInfo>();

        var orders = columns.Select(ExcelTypeMetadata.GetColumnOrder).ToArray();
        var maximumOrder = orders.Where(static order => order is >= 1).DefaultIfEmpty(0).Max() ?? 0;
        var result = new ExcelColumnInfo?[Math.Max(columns.Length, maximumOrder)];
        var placed = new bool[columns.Length];

        PlaceExplicitColumns(columns, orders, result, placed);
        FillEmptySlots(columns, orders, result, placed);
        return result.OfType<ExcelColumnInfo>().ToArray();
    }

    private static void PlaceExplicitColumns(
        IReadOnlyList<ExcelColumnSource> columns,
        IReadOnlyList<int?> orders,
        IList<ExcelColumnInfo?> result,
        IList<bool> placed)
    {
        for (var index = 0; index < columns.Count; index++)
        {
            var order = orders[index];
            if (order is not >= 1 || result[order.Value - 1] != null)
                continue;

            result[order.Value - 1] = CreateColumn(columns[index], order, index, order.Value);
            placed[index] = true;
        }
    }

    private static void FillEmptySlots(
        IReadOnlyList<ExcelColumnSource> columns,
        IReadOnlyList<int?> orders,
        IList<ExcelColumnInfo?> result,
        IReadOnlyList<bool> placed)
    {
        var columnIndex = 0;
        for (var excelIndex = 0; excelIndex < result.Count && columnIndex < columns.Count; excelIndex++)
        {
            if (result[excelIndex] != null)
                continue;

            while (columnIndex < columns.Count && placed[columnIndex])
                columnIndex++;

            if (columnIndex >= columns.Count)
                continue;

            result[excelIndex] = CreateColumn(
                columns[columnIndex],
                orders[columnIndex],
                columnIndex,
                excelIndex + 1);
            columnIndex++;
        }
    }

    private static ExcelColumnInfo CreateColumn(
        ExcelColumnSource column,
        int? explicitOrder,
        int declarationIndex,
        int excelIndex) =>
        new(column, explicitOrder, declarationIndex, excelIndex);
}
