using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using ExcelGen.Runtime.Writing;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. Worksheet and column settings must be made before the first cell is
/// written, and cells must be written from left to right and top to bottom.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Adds a sheet. The items are read and written each time the workbook is saved, not before.
    /// </summary>
    public static void AddSheet<T>(
        ExcelWorkbook workbook,
        string name,
        IEnumerable<T> items,
        Action<ExcelWorksheet, IEnumerable<T>> write)
    {
        if (workbook == null) throw new ArgumentNullException(nameof(workbook));
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (write == null) throw new ArgumentNullException(nameof(write));

        workbook.Package.AddSheet(new SheetSource<T>(name, items, write));
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// Adds a sheet with rows that come in while the workbook is saved. Such a workbook can only be saved asynchronously.
    /// </summary>
    public static void AddAsyncSheet<T>(
        ExcelWorkbook workbook,
        string name,
        IAsyncEnumerable<T> items,
        Action<ExcelWorksheet> start,
        Action<ExcelWorksheet, int, T> writeRow,
        Action<ExcelWorksheet, int>? writeTotals)
    {
        if (workbook == null) throw new ArgumentNullException(nameof(workbook));
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (start == null) throw new ArgumentNullException(nameof(start));
        if (writeRow == null) throw new ArgumentNullException(nameof(writeRow));

        workbook.Package.AddSheet(new AsyncSheetSource<T>(name, items, start, writeRow, writeTotals));
    }
#endif

    public static void SetHeaderCell(ExcelWorksheet worksheet, int row, int col, string text) =>
        Unwrap(worksheet).WriteHeader(row, col, text);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, string? value)
    {
        if (value != null)
            Unwrap(worksheet).WriteText(row, col, value);
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, Guid value) =>
        Unwrap(worksheet).WriteGuid(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, Guid? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    /// <summary>
    /// Writes a character as text. The default value of <c>char</c> gives an empty cell.
    /// </summary>
    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, char value)
    {
        if (value != '\0')
            Unwrap(worksheet).WriteText(row, col, value.ToString());
    }

    /// <inheritdoc cref="SetCellValue(ExcelWorksheet, int, int, char)" />
    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, char? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, bool value) =>
        Unwrap(worksheet).WriteBoolean(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, bool? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, long value) =>
        Unwrap(worksheet).WriteNumber(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, long? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, float value)
    {
        EnsureFinite(value);
        Unwrap(worksheet).WriteNumber(row, col, value);
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, float? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, double value)
    {
        EnsureFinite(value);
        Unwrap(worksheet).WriteNumber(row, col, value);
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, double? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, decimal value) =>
        Unwrap(worksheet).WriteNumber(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, decimal? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, DateTime value) =>
        Unwrap(worksheet).WriteDate(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, DateTime? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, TimeSpan value) =>
        Unwrap(worksheet).WriteTime(row, col, value);

    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, TimeSpan? value)
    {
        if (value.HasValue)
            SetCellValue(worksheet, row, col, value.GetValueOrDefault());
    }

    /// <summary>
    /// Writes a time of day such as 13:30:00. Use SetCellValue for elapsed time, which can be longer than a day.
    /// </summary>
    public static void SetTimeOfDay(ExcelWorksheet worksheet, int row, int col, TimeSpan value) =>
        Unwrap(worksheet).WriteTimeOfDay(row, col, value);

    /// <inheritdoc cref="SetTimeOfDay(ExcelWorksheet, int, int, TimeSpan)" />
    public static void SetTimeOfDay(ExcelWorksheet worksheet, int row, int col, TimeSpan? value)
    {
        if (value.HasValue)
            SetTimeOfDay(worksheet, row, col, value.GetValueOrDefault());
    }

    /// <summary>
    /// Allows checkboxes in the workbook, which need an extra part in the file.
    /// </summary>
    public static void EnableCheckboxes(ExcelWorkbook workbook)
    {
        if (workbook == null) throw new ArgumentNullException(nameof(workbook));

        workbook.Package.HasCheckboxes = true;
    }

    /// <summary>
    /// Writes a checkbox. Requires <see cref="EnableCheckboxes"/>.
    /// </summary>
    public static void SetCheckbox(ExcelWorksheet worksheet, int row, int col, bool? value)
    {
        if (value.HasValue)
            Unwrap(worksheet).WriteCheckbox(row, col, value.GetValueOrDefault());
    }

    /// <summary>
    /// Writes a web or email address that can be clicked. Other addresses, and those longer than 255 characters,
    /// are written as text.
    /// </summary>
    public static void SetLink(ExcelWorksheet worksheet, int row, int col, Uri? value)
    {
        if (value != null)
            Unwrap(worksheet).WriteLink(row, col, value);
    }

    /// <summary>
    /// Writes enums and property types without a dedicated overload. Unknown types are written as text.
    /// </summary>
    public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, object? value)
    {
        switch (value)
        {
            case null: break;
            case Enum enumValue: SetCellValue(worksheet, row, col, enumValue.ToString()); break;
            case string text: SetCellValue(worksheet, row, col, text); break;
            case bool boolean: SetCellValue(worksheet, row, col, boolean); break;
            case sbyte or byte or short or ushort or int or uint or long:
                SetCellValue(worksheet, row, col, Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case ulong number: SetCellValue(worksheet, row, col, (decimal)number); break;
            case float number: SetCellValue(worksheet, row, col, number); break;
            case double number: SetCellValue(worksheet, row, col, number); break;
            case decimal number: SetCellValue(worksheet, row, col, number); break;
            case DateTime date: SetCellValue(worksheet, row, col, date); break;
            case DateTimeOffset date: SetCellValue(worksheet, row, col, date.DateTime); break;
            case TimeSpan time: SetCellValue(worksheet, row, col, time); break;
            case Uri link: SetLink(worksheet, row, col, link); break;
#if NET8_0_OR_GREATER
            case DateOnly date: SetCellValue(worksheet, row, col, date.ToDateTime(TimeOnly.MinValue)); break;
            case TimeOnly time: SetTimeOfDay(worksheet, row, col, time.ToTimeSpan()); break;
#endif
            default: SetCellValue(worksheet, row, col, Convert.ToString(value, CultureInfo.CurrentCulture)); break;
        }
    }

    private static void EnsureFinite(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new ArgumentException("Excel cannot store NaN or infinity.", nameof(value));
    }

    private static SheetWriter Unwrap(ExcelWorksheet worksheet) => worksheet.Writer;
}
