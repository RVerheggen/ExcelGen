using System;
using System.Globalization;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Apply the default wrap-text behavior for the worksheet.
    /// </summary>
    public static void SetWorksheetWrapText(ExcelWorksheet worksheet, WrapText wrapText) =>
        Unwrap(worksheet).SetWrap(wrapText switch
        {
            WrapText.None => false,
            WrapText.Wrap => true,
            _ => throw new ArgumentOutOfRangeException(nameof(wrapText), wrapText, "Unsupported worksheet wrap-text value")
        });

    /// <summary>
    /// Apply a default font for the worksheet. An empty name or non-positive size keeps the default.
    /// </summary>
    public static void SetDefaultFont(ExcelWorksheet worksheet, string? fontName, double fontSize) =>
        Unwrap(worksheet).SetFont(fontName, fontSize);

    /// <summary>
    /// Set the background color (RGB) of header cells up to and including the last column.
    /// </summary>
    public static void SetHeaderBackgroundColor(ExcelWorksheet worksheet, byte r, byte g, byte b, int lastColIndex) =>
        Unwrap(worksheet).SetHeaderFill(
            string.Format(CultureInfo.InvariantCulture, "FF{0:X2}{1:X2}{2:X2}", r, g, b),
            lastColIndex);

    /// <summary>
    /// Keep the first row visible while scrolling.
    /// </summary>
    public static void FreezeHeaderRow(ExcelWorksheet worksheet) => Unwrap(worksheet).FreezeHeaderRow();

    /// <summary>
    /// Add buttons to the first row that filter and sort the rows below it.
    /// </summary>
    public static void EnableAutoFilter(ExcelWorksheet worksheet, int firstColIndex, int lastColIndex) =>
        Unwrap(worksheet).EnableAutoFilter(firstColIndex, lastColIndex);
}
