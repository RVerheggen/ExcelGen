using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
/// </summary>
public static partial class ExcelGenRuntime
{
    /// <summary>
    /// Set column width by Excel character units.
    /// </summary>
    public static void SetColumnWidthChars(ExcelWorksheet worksheet, int col, double widthInCharUnits)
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
