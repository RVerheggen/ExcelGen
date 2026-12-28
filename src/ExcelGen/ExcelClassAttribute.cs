using System;

namespace ExcelGen;

/// <summary>
/// Specifies default Excel formatting and behavior for a class. Settings that are left out follow
/// <see cref="ExcelDefaultsAttribute"/>, if the project has one.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ExcelClassAttribute : Attribute
{
    /// <summary>
    /// Whether columns should be auto-sized after writing data.
    /// </summary>
    public bool AutoSizeColumns { get; set; } = false;

    /// <summary>
    /// Whether the header row stays visible while scrolling.
    /// </summary>
    public bool FreezeHeader { get; set; } = false;

    /// <summary>
    /// Whether the header row gets buttons to filter and sort the rows.
    /// </summary>
    public bool AutoFilter { get; set; } = false;

    /// <summary>
    /// Default font size for the worksheet.
    /// Explicit values must be greater than zero.
    /// </summary>
    public double FontSize { get; set; } = 11;

    /// <summary>
    /// Default font name for the worksheet.
    /// </summary>
    public string FontName { get; set; } = "Calibri";

    /// <summary>
    /// Whether long text continues on the next line, for every cell in the worksheet. Columns can differ from it.
    /// </summary>
    public bool WrapText { get; set; } = false;

    /// <summary>
    /// Header background color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? HeaderBackgroundColor { get; set; }

    /// <summary>
    /// Header text color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? HeaderTextColor { get; set; }

    /// <summary>
    /// Excel format of dates without a time, such as "dd-MM-yyyy". Without it, dates follow the regional settings of
    /// the reader. Does not apply to columns that set <see cref="ExcelColumnAttribute.Format"/>.
    /// </summary>
    public string? DateFormat { get; set; }

    /// <summary>
    /// Excel format of dates with a time, such as "dd-MM-yyyy HH:mm". Without it, they follow the regional settings of
    /// the reader. Does not apply to columns that set <see cref="ExcelColumnAttribute.Format"/>.
    /// </summary>
    public string? DateTimeFormat { get; set; }

    /// <summary>
    /// Excel format of <see cref="decimal"/>, <see cref="double"/> and <see cref="float"/> values, such as "#,##0.00".
    /// Does not apply to whole numbers or to columns that set <see cref="ExcelColumnAttribute.Format"/>.
    /// </summary>
    public string? DecimalFormat { get; set; }

    /// <summary>
    /// Text in the first visible column of the totals row, unless that column has a total itself. An empty text
    /// leaves the cell empty. The row only appears when a column sets <see cref="ExcelColumnAttribute.Total"/>.
    /// </summary>
    public string TotalLabel { get; set; } = "Total";

    /// <summary>
    /// Allows gaps in column ordering without diagnostics.
    /// </summary>
    public bool AllowOrderGaps { get; set; } = false;
}
