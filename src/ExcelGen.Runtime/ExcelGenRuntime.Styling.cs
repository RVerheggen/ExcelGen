using System;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
/// </summary>
public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Apply the default wrap-text behavior for the worksheet.
    /// </summary>
    public static void SetWorksheetWrapText(ExcelWorksheet worksheet, WrapText wrapText)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        ws.Style.Alignment.WrapText = wrapText switch
        {
            WrapText.None => false,
            WrapText.Wrap => true,
            _ => throw new ArgumentOutOfRangeException(nameof(wrapText), wrapText, "Unsupported worksheet wrap-text value")
        };
    }

    /// <summary>
    /// Apply a default font for the worksheet.
    /// </summary>
    public static void SetDefaultFont(ExcelWorksheet worksheet, string? fontName, double fontSize)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        if (!string.IsNullOrEmpty(fontName))
        {
            ws.Style.Font.FontName = fontName;
        }

        if (fontSize > 0)
        {
            ws.Style.Font.FontSize = fontSize;
        }
    }

    /// <summary>
    /// Set header background color (RGB).
    /// </summary>
    public static void SetHeaderBackgroundColor(ExcelWorksheet worksheet, byte r, byte g, byte b, int lastColIndex)
    {
        var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
        
        // set for header row (row 1) until the last column index
        ws.Range(1, 1, 1, lastColIndex)
            .Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromArgb(r, g, b);
    }
}
