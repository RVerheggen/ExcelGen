// ExcelGen.Runtime/ExcelGenRuntime.cs
using System;
using ClosedXML.Excel;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime
{
    /// <summary>
    /// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
    /// </summary>
    public static class ExcelGenRuntime
    {
        public static ExcelWorksheet EnsureWorksheet(ExcelWorkbook workbook, string name)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Sheet name required", nameof(name));

            var wb = WorkbookFactory.Unwrap(workbook);
            var ws = wb.Worksheets.Add(name);
            return WorkbookFactory.WrapWorksheet(ws);
        }

        public static void SetCellValue(ExcelWorksheet worksheet, int row, int col, object? value)
        {
            var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
            ws.Cell(row, col).SetValue(XLCellValue.FromObject(value));
        }

        public static void SetHeaderCell(ExcelWorksheet worksheet, int row, int col, string text)
        {
            var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
            var c = ws.Cell(row, col);
            c.Value = text;
            c.Style.Font.Bold = true;
        }

        public static void SetColumnWidth(ExcelWorksheet worksheet, int col, double width)
        {
            var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
            ws.Column(col).Width = width;
        }

        public static void SetCellNumberFormat(ExcelWorksheet worksheet, int row, int col, string format)
        {
            var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
            ws.Cell(row, col).Style.NumberFormat.Format = format;
        }

        public static void AdjustColumnsToContents(ExcelWorksheet worksheet)
        {
            var ws = WorkbookFactory.UnwrapWorksheet(worksheet);
            ws.Columns().AdjustToContents();
        }

        private static void Save(ExcelWorkbook workbook, string path)
        {
            var wb = WorkbookFactory.Unwrap(workbook);
            wb.SaveAs(path);
        }

        // optional helper extension to mimic workbook.SaveAs on the public abstraction
        public static void SaveAs(this ExcelWorkbook workbook, string path) => Save(workbook, path);
    }
}
