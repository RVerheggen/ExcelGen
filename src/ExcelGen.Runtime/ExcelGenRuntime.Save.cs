using System;
using ClosedXML.Excel;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
/// </summary>
public static partial class ExcelGenRuntime
{
    public static void SaveAs(this ExcelWorkbook workbook, string path)
    {
        var wb = WorkbookFactory.Unwrap(workbook);
        wb.SaveAs(path);
    }
}