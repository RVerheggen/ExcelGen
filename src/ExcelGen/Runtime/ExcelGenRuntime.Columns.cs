using System;
using ExcelGen.Runtime.Writing;

namespace ExcelGen.Runtime;

public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Set whether an Excel column is hidden.
    /// </summary>
    public static void SetColumnHidden(ExcelWorksheet worksheet, int col, bool isHidden) =>
        Unwrap(worksheet).ConfigureColumn(col).IsHidden = isHidden;

    /// <summary>
    /// Set the number format for every data cell in an Excel column. The header keeps its own format.
    /// </summary>
    public static void SetColumnNumberFormat(ExcelWorksheet worksheet, int col, string format) =>
        Unwrap(worksheet).ConfigureColumn(col).Format = string.IsNullOrWhiteSpace(format) ? null : format;

    /// <summary>
    /// Set the formats of an Excel column whose dates can have a time, one for dates without and one for dates with it.
    /// Null keeps the regional format of the reader. The number format of the column takes precedence.
    /// </summary>
    public static void SetColumnDateFormats(ExcelWorksheet worksheet, int col, string? dateFormat, string? dateTimeFormat) =>
        Unwrap(worksheet).ConfigureColumn(col).DateFormats = new DateFormats(
            string.IsNullOrWhiteSpace(dateFormat) ? null : dateFormat,
            string.IsNullOrWhiteSpace(dateTimeFormat) ? null : dateTimeFormat);

    /// <summary>
    /// Set horizontal alignment for every cell in an Excel column.
    /// </summary>
    public static void SetColumnHorizontalAlignment(
        ExcelWorksheet worksheet,
        int col,
        ExcelHorizontalAlignment alignment)
    {
        if (alignment is < ExcelHorizontalAlignment.General or > ExcelHorizontalAlignment.Distributed)
            throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported horizontal alignment");

        Unwrap(worksheet).ConfigureColumn(col).Horizontal = alignment;
    }

    /// <summary>
    /// Set vertical alignment for every cell in an Excel column.
    /// </summary>
    public static void SetColumnVerticalAlignment(
        ExcelWorksheet worksheet,
        int col,
        ExcelVerticalAlignment alignment)
    {
        if (alignment is < ExcelVerticalAlignment.Top or > ExcelVerticalAlignment.Distributed)
            throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported vertical alignment");

        Unwrap(worksheet).ConfigureColumn(col).Vertical = alignment;
    }

    /// <summary>
    /// Set wrap-text behavior for every cell in an Excel column.
    /// </summary>
    public static void SetColumnWrapText(ExcelWorksheet worksheet, int col, bool wrapText) =>
        Unwrap(worksheet).ConfigureColumn(col).Wrap = wrapText;

    /// <summary>
    /// Set the text color (RGB) of the data cells in an Excel column.
    /// </summary>
    public static void SetColumnTextColor(ExcelWorksheet worksheet, int col, byte r, byte g, byte b) =>
        Unwrap(worksheet).ConfigureColumn(col).TextColor = GetArgb(r, g, b);

    /// <summary>
    /// Set the background color (RGB) of the data cells in an Excel column. Call <see cref="CompleteRow"/> after
    /// each row, so that cells without a value get the color too.
    /// </summary>
    public static void SetColumnBackgroundColor(ExcelWorksheet worksheet, int col, byte r, byte g, byte b) =>
        Unwrap(worksheet).SetColumnFill(col, GetArgb(r, g, b));

    /// <summary>
    /// Prepare another style for a column, to use for some of its cells. The styles are numbered from 1.
    /// Colors are written as AARRGGBB, or null to keep the one of the column.
    /// </summary>
    public static void AddColumnStyle(ExcelWorksheet worksheet, int col, string? textColor, string? backgroundColor, bool isBold) =>
        Unwrap(worksheet).AddColumnStyle(col, textColor, backgroundColor, isBold);

    /// <summary>
    /// Use a style from <see cref="AddColumnStyle"/> for the next cells of a column, or 0 for its normal style.
    /// </summary>
    public static void UseColumnStyle(ExcelWorksheet worksheet, int col, int style) =>
        Unwrap(worksheet).UseColumnStyle(col, style);

    /// <summary>
    /// Give the remaining cells of a row the background color of their column.
    /// </summary>
    public static void CompleteRow(ExcelWorksheet worksheet, int row) => Unwrap(worksheet).CompleteRow(row);

    /// <summary>
    /// Give the cells of an Excel column a formula, which is stored next to their value. The formula consists of the
    /// texts with a cell of the same row between each of them. Without one of those columns, only the values remain.
    /// </summary>
    public static void SetColumnFormula(ExcelWorksheet worksheet, int col, string[] texts, int[] columns)
    {
        if (texts == null) throw new ArgumentNullException(nameof(texts));
        if (columns == null) throw new ArgumentNullException(nameof(columns));
        if (texts.Length != columns.Length + 1)
            throw new ArgumentException("There must be one more text than there are columns.", nameof(texts));

        // Removed columns have position zero.
        if (Array.TrueForAll(columns, static column => column > 0))
            Unwrap(worksheet).ConfigureColumn(col).Formula = new ColumnFormula(texts, columns);
    }

    /// <summary>
    /// Calculate a total for an Excel column, for use by the methods that write totals.
    /// </summary>
    public static void SetColumnTotal(ExcelWorksheet worksheet, int col, ExcelTotal total)
    {
        if (total is < ExcelTotal.None or > ExcelTotal.Max)
            throw new ArgumentOutOfRangeException(nameof(total), total, "Unsupported total");

        Unwrap(worksheet).ConfigureColumn(col).Total = total == ExcelTotal.None ? null : new ColumnTotal(total);
    }

    /// <summary>
    /// Write the totals below the data, unless there is no data. The label is left out when its column is zero.
    /// </summary>
    public static void WriteTotals(ExcelWorksheet worksheet, int row, int labelCol, string label) =>
        Unwrap(worksheet).WriteTotals(row, labelCol, label);

    /// <summary>
    /// Set column width by Excel character units. Takes precedence over automatic sizing.
    /// </summary>
    public static void SetColumnWidth(ExcelWorksheet worksheet, int col, double widthInCharUnits) =>
        Unwrap(worksheet).ConfigureColumn(col).Width = widthInCharUnits;

    /// <summary>
    /// Make a column wide enough to show dates or elapsed times, because Excel shows #### when they do not fit.
    /// Has no effect on columns with an explicit width or on worksheets with automatic sizing.
    /// </summary>
    public static void ReserveDateWidth(ExcelWorksheet worksheet, int col, bool isElapsedTime) =>
        Unwrap(worksheet).ConfigureColumn(col).DateSample =
            isElapsedTime ? SheetColumn.ElapsedTimeSample : SheetColumn.DateTimeSample;

    /// <summary>
    /// Like <see cref="ReserveDateWidth"/>, for dates that never have a time.
    /// </summary>
    public static void ReserveDateOnlyWidth(ExcelWorksheet worksheet, int col) =>
        Unwrap(worksheet).ConfigureColumn(col).DateSample = SheetColumn.DateOnlySample;

    /// <summary>
    /// Like <see cref="ReserveDateWidth"/>, for times of day.
    /// </summary>
    public static void ReserveTimeOfDayWidth(ExcelWorksheet worksheet, int col) =>
        Unwrap(worksheet).ConfigureColumn(col).DateSample = SheetColumn.TimeOfDaySample;

    /// <summary>
    /// Size columns without an explicit width to fit the cells written to them.
    /// </summary>
    public static void EnableColumnAutoSize(ExcelWorksheet worksheet) => Unwrap(worksheet).EnableAutoSize();
}
