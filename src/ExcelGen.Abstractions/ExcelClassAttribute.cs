using System;

namespace ExcelGen.Abstractions;

/// <summary>
/// Specifies default Excel formatting and behavior for a class.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ExcelClassAttribute : Attribute
{
    /// <summary>
    /// Whether columns should be auto-sized after writing data.
    /// </summary>
    public bool AutoSizeColumns { get; set; }

    /// <summary>
    /// Default font size for the worksheet.
    /// </summary>
    public double FontSize { get; set; } = 11;

    /// <summary>
    /// Default font name for the worksheet.
    /// </summary>
    public string FontName { get; set; } = "Calibri";

    /// <summary>
    /// Default wrap text behavior for all cells.
    /// </summary>
    public WrapText WrapText { get; set; } = WrapText.None;

    /// <summary>
    /// Background color for the header row.
    /// </summary>
    public ExcelColor HeaderBackgroundColor { get; set; }
        = default; // defaults to (0,0,0) unless overridden
}