using System;
using ClosedXML.Excel;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
/// </summary>
public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Set whether an Excel column is hidden.
    /// </summary>
    public static void SetColumnHidden(ExcelWorksheet worksheet, int col, bool isHidden)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        var column = ws.Column(col);
        if (isHidden)
            column.Hide();
        else
            column.Unhide();
    }

    /// <summary>
    /// Set the number format for every cell in an Excel column.
    /// </summary>
    public static void SetColumnNumberFormat(ExcelWorksheet worksheet, int col, string format)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Column(col).Style.NumberFormat.Format = format;
    }

    /// <summary>
    /// Set horizontal alignment for every cell in an Excel column.
    /// </summary>
    public static void SetColumnHorizontalAlignment(
        ExcelWorksheet worksheet,
        int col,
        ExcelHorizontalAlignment alignment)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Column(col).Style.Alignment.Horizontal = alignment switch
        {
            ExcelHorizontalAlignment.General => XLAlignmentHorizontalValues.General,
            ExcelHorizontalAlignment.Left => XLAlignmentHorizontalValues.Left,
            ExcelHorizontalAlignment.Center => XLAlignmentHorizontalValues.Center,
            ExcelHorizontalAlignment.Right => XLAlignmentHorizontalValues.Right,
            ExcelHorizontalAlignment.Fill => XLAlignmentHorizontalValues.Fill,
            ExcelHorizontalAlignment.Justify => XLAlignmentHorizontalValues.Justify,
            ExcelHorizontalAlignment.CenterContinuous => XLAlignmentHorizontalValues.CenterContinuous,
            ExcelHorizontalAlignment.Distributed => XLAlignmentHorizontalValues.Distributed,
            _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported horizontal alignment")
        };
    }

    /// <summary>
    /// Set vertical alignment for every cell in an Excel column.
    /// </summary>
    public static void SetColumnVerticalAlignment(
        ExcelWorksheet worksheet,
        int col,
        ExcelVerticalAlignment alignment)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Column(col).Style.Alignment.Vertical = alignment switch
        {
            ExcelVerticalAlignment.Top => XLAlignmentVerticalValues.Top,
            ExcelVerticalAlignment.Center => XLAlignmentVerticalValues.Center,
            ExcelVerticalAlignment.Bottom => XLAlignmentVerticalValues.Bottom,
            ExcelVerticalAlignment.Justify => XLAlignmentVerticalValues.Justify,
            ExcelVerticalAlignment.Distributed => XLAlignmentVerticalValues.Distributed,
            _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported vertical alignment")
        };
    }

    /// <summary>
    /// Set wrap-text behavior for every cell in an Excel column.
    /// </summary>
    public static void SetColumnWrapText(ExcelWorksheet worksheet, int col, WrapText wrapText)
    {
        if (wrapText == WrapText.Inherit)
            return;

        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Column(col).Style.Alignment.WrapText = wrapText switch
        {
            WrapText.None => false,
            WrapText.Wrap => true,
            _ => throw new ArgumentOutOfRangeException(nameof(wrapText), wrapText, "Unsupported column wrap-text value")
        };
    }

    /// <summary>
    /// Set column width by Excel character units.
    /// </summary>
    public static void SetColumnWidth(ExcelWorksheet worksheet, int col, double widthInCharUnits)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Column(col).Width = widthInCharUnits;
    }
    
    /// <summary>
    /// Adjust all columns to contents.
    /// </summary>
    public static void AdjustColumnsToContents(ExcelWorksheet worksheet)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Columns().AdjustToContents();
    }
}
