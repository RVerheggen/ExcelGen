using System;
using System.Collections.Generic;

namespace ExcelGen.Runtime;

public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Creates the choices for a column, starting with the settings of its attribute.
    /// </summary>
    public static ExcelColumnSettings CreateColumnSettings(string header, bool isHidden) => new(header, isHidden);

    /// <summary>
    /// Checks the choices and fixes them. Returns the new position of each column, or zero for removed columns.
    /// The positions must go from left to right.
    /// </summary>
    public static int[] CompleteColumns(int[] positions, ExcelColumnSettings[] columns)
    {
        if (positions == null) throw new ArgumentNullException(nameof(positions));
        if (columns == null) throw new ArgumentNullException(nameof(columns));

        var headers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new int[columns.Length];
        var removed = 0;
        for (var index = 0; index < columns.Length; index++)
        {
            var column = columns[index];
            column.Complete();
            if (column.IsRemoved)
            {
                removed++;
                continue;
            }

            if (!headers.Add(column.Header))
                throw new InvalidOperationException($"Two columns have the header '{column.Header}'. Every column needs its own header.");

            result[index] = positions[index] - removed;
        }

        return removed < columns.Length
            ? result
            : throw new InvalidOperationException("All columns are removed. Keep at least one column.");
    }

    /// <summary>
    /// Returns the first position from <see cref="CompleteColumns"/> that is in use.
    /// </summary>
    public static int GetFirstColumn(int[] columns) => Array.Find(columns, static column => column > 0);

    /// <summary>
    /// Returns the last position from <see cref="CompleteColumns"/> that is in use.
    /// </summary>
    public static int GetLastColumn(int[] columns) => Array.FindLast(columns, static column => column > 0);

    /// <summary>
    /// Write the totals below the data, unless there is no data or no column with a total. The label goes to the first
    /// visible column, unless that has a total itself.
    /// </summary>
    public static void WriteTotals(ExcelWorksheet worksheet, int row, int[] columns, string label) =>
        Unwrap(worksheet).WriteTotals(row, columns, label);
}
