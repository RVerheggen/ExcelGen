using System;

namespace ExcelGen;

/// <summary>
/// Specifies default Excel formatting and behavior for a class.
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
    /// Default wrap-text behavior for every cell in the worksheet.
    /// <see cref="ExcelWrapText.Inherit"/> is not valid at class level.
    /// </summary>
    public ExcelWrapText WrapText { get; set; } = ExcelWrapText.None;

    /// <summary>
    /// Header background color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string HeaderBackgroundColor { get; set; } = ExcelColors.White;

    /// <summary>
    /// Header text color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? HeaderTextColor { get; set; }

    /// <summary>
    /// Allows gaps in column ordering without diagnostics.
    /// </summary>
    public bool AllowOrderGaps { get; set; } = false;
}
