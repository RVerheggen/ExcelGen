using ClosedXML.Excel;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

public static class WorkbookFactory
{
    public static ExcelWorkbook Create()
    {
        // create real ClosedXML workbook internally and wrap it
        var wb = new XLWorkbook();
        return new ExcelWorkbook(wb);
    }

    internal static XLWorkbook Unwrap(ExcelWorkbook workbook)
    {
        return (XLWorkbook)workbook.InnerWorkbook;
    }

    internal static ExcelWorksheet WrapWorksheet(IXLWorksheet ws)
    {
        return new ExcelWorksheet(ws);
    }

    internal static IXLWorksheet UnwrapWorksheet(ExcelWorksheet worksheet)
    {
        return (IXLWorksheet)worksheet.InnerWorksheet;
    }
}