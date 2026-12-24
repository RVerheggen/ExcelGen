using System.Globalization;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using ExcelGen.Runtime;
using LargeXlsx;
using MiniExcelLib.OpenXml;
using NPOI.SS.UserModel;
using NPOI.XSSF.Streaming;
using NPOI.XSSF.UserModel;
using OfficeOpenXml;
using SpreadCheetah;
using CompressionLevel = System.IO.Compression.CompressionLevel;
using X = DocumentFormat.OpenXml.Spreadsheet;

namespace ExcelGen.Benchmarks;

/// <summary>The same export with each library: one sheet with a bold header row and formatted dates.</summary>
internal static class Exporters
{
    public static void ExcelGen(List<Order> orders, Stream stream, CompressionLevel level) =>
        orders.ToExcel().SaveTo(stream, level);

    public static void SpreadCheetah(List<Order> orders, Stream stream, SpreadCheetahCompressionLevel level)
    {
        WriteAsync().GetAwaiter().GetResult();

        async Task WriteAsync()
        {
            await using var spreadsheet = await Spreadsheet.CreateNewAsync(stream, new SpreadCheetahOptions { CompressionLevel = level });
            var bold = new SpreadCheetah.Styling.Style();
            bold.Font.Bold = true;
            var header = spreadsheet.AddStyle(bold);
            await spreadsheet.StartWorksheetAsync("Orders", OrderRowContext.Default.Order);
            await spreadsheet.AddHeaderRowAsync(OrderRowContext.Default.Order, header);
            await spreadsheet.AddRangeAsRowsAsync(orders, OrderRowContext.Default.Order);
            await spreadsheet.FinishAsync();
        }
    }

    public static void LargeXlsx(List<Order> orders, Stream stream, XlsxCompressionLevel level)
    {
        // Cell references are optional. The fastest libraries leave them out, so do that here too.
        using var writer = new XlsxWriter(stream, level, requireCellReferences: false);
        var header = XlsxStyle.Default.With(XlsxFont.Default.WithBold());
        var date = XlsxStyle.Default.With(new XlsxNumberFormat(Order.DateFormat));
        writer.BeginWorksheet("Orders").BeginRow();
        foreach (var name in Order.Headers)
        {
            writer.Write(name, header);
        }

        foreach (var order in orders)
        {
            writer.BeginRow()
                .Write(order.Id).Write(order.Number).Write(order.Customer).Write(order.City).Write(order.Product)
                .Write(order.Quantity).Write(order.Price).Write(order.Weight).Write(order.IsPaid).Write(order.Date, date);
        }

        writer.Commit();
    }

    public static void MiniExcel(List<Order> orders, Stream stream) =>
        MiniExcelLib.MiniExcelV2.Exporters.GetOpenXmlExporter().Export(stream, orders, true, "Orders", new OpenXmlConfiguration { AutoFilter = false });

    /// <summary>The streaming writer, which is the fastest way to use the SDK.</summary>
    public static void OpenXmlSdk(List<Order> orders, Stream stream)
    {
        using var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook);
        var workbook = document.AddWorkbookPart();
        var sheet = workbook.AddNewPart<WorksheetPart>();
        workbook.Workbook = new X.Workbook(new X.Sheets(new X.Sheet { Name = "Orders", SheetId = 1, Id = workbook.GetIdOfPart(sheet) }));
        workbook.AddNewPart<WorkbookStylesPart>().Stylesheet = new X.Stylesheet(
            new X.NumberingFormats(new X.NumberingFormat { NumberFormatId = 164, FormatCode = Order.DateFormat }),
            new X.Fonts(new X.Font(), new X.Font(new X.Bold())),
            new X.Fills(new X.Fill(new X.PatternFill { PatternType = X.PatternValues.None }), new X.Fill(new X.PatternFill { PatternType = X.PatternValues.Gray125 })),
            new X.Borders(new X.Border()),
            new X.CellFormats(
                new X.CellFormat(),
                new X.CellFormat { FontId = 1, ApplyFont = true },
                new X.CellFormat { NumberFormatId = 164, ApplyNumberFormat = true }));

        using var writer = OpenXmlWriter.Create(sheet);
        var row = new X.Row();
        var number = new X.Cell();
        var date = new X.Cell { StyleIndex = 2 };
        var boolean = new X.Cell { DataType = X.CellValues.Boolean };
        var text = new X.Cell { DataType = X.CellValues.InlineString };
        var header = new X.Cell { DataType = X.CellValues.InlineString, StyleIndex = 1 };
        var inline = new X.InlineString();

        writer.WriteStartElement(new X.Worksheet());
        writer.WriteStartElement(new X.SheetData());
        writer.WriteStartElement(row);
        foreach (var name in Order.Headers)
        {
            WriteText(header, name);
        }

        writer.WriteEndElement();
        foreach (var order in orders)
        {
            writer.WriteStartElement(row);
            WriteValue(number, order.Id.ToString(CultureInfo.InvariantCulture));
            WriteText(text, order.Number);
            WriteText(text, order.Customer);
            WriteText(text, order.City);
            WriteText(text, order.Product);
            WriteValue(number, order.Quantity.ToString(CultureInfo.InvariantCulture));
            WriteValue(number, order.Price.ToString(CultureInfo.InvariantCulture));
            WriteValue(number, order.Weight.ToString(CultureInfo.InvariantCulture));
            WriteValue(boolean, order.IsPaid ? "1" : "0");
            WriteValue(date, order.Date.ToOADate().ToString(CultureInfo.InvariantCulture));
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
        writer.WriteEndElement();

        void WriteValue(X.Cell cell, string value)
        {
            writer.WriteStartElement(cell);
            writer.WriteElement(new X.CellValue(value));
            writer.WriteEndElement();
        }

        void WriteText(X.Cell cell, string value)
        {
            writer.WriteStartElement(cell);
            writer.WriteStartElement(inline);
            writer.WriteElement(new X.Text(value));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
    }

    public static void ClosedXml(List<Order> orders, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Orders");
        for (var i = 0; i < Order.Headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = Order.Headers[i];
        }

        var row = 1;
        foreach (var order in orders)
        {
            row++;
            sheet.Cell(row, 1).Value = order.Id;
            sheet.Cell(row, 2).Value = order.Number;
            sheet.Cell(row, 3).Value = order.Customer;
            sheet.Cell(row, 4).Value = order.City;
            sheet.Cell(row, 5).Value = order.Product;
            sheet.Cell(row, 6).Value = order.Quantity;
            sheet.Cell(row, 7).Value = order.Price;
            sheet.Cell(row, 8).Value = order.Weight;
            sheet.Cell(row, 9).Value = order.IsPaid;
            sheet.Cell(row, 10).Value = order.Date;
        }

        sheet.Range(2, 10, row, 10).Style.NumberFormat.Format = Order.DateFormat;
        sheet.Range(1, 1, 1, Order.Headers.Length).Style.Font.Bold = true;
        workbook.SaveAs(stream);
    }

    public static void EpPlus(List<Order> orders, Stream stream)
    {
        using var package = new ExcelPackage();
        var sheet = package.Workbook.Worksheets.Add("Orders");
        for (var i = 0; i < Order.Headers.Length; i++)
        {
            sheet.SetValue(1, i + 1, Order.Headers[i]);
        }

        var row = 1;
        foreach (var order in orders)
        {
            row++;
            sheet.SetValue(row, 1, order.Id);
            sheet.SetValue(row, 2, order.Number);
            sheet.SetValue(row, 3, order.Customer);
            sheet.SetValue(row, 4, order.City);
            sheet.SetValue(row, 5, order.Product);
            sheet.SetValue(row, 6, order.Quantity);
            sheet.SetValue(row, 7, order.Price);
            sheet.SetValue(row, 8, order.Weight);
            sheet.SetValue(row, 9, order.IsPaid);
            sheet.SetValue(row, 10, order.Date);
        }

        sheet.Cells[2, 10, row, 10].Style.Numberformat.Format = Order.DateFormat;
        sheet.Cells[1, 1, 1, Order.Headers.Length].Style.Font.Bold = true;
        package.SaveAs(stream);
    }

    public static void Npoi(List<Order> orders, Stream stream)
    {
        using var workbook = new XSSFWorkbook();
        Npoi(workbook, orders, stream);
    }

    /// <summary>NPOI's streaming variant, meant for large files.</summary>
    public static void NpoiStreaming(List<Order> orders, Stream stream)
    {
        using var workbook = new SXSSFWorkbook();
        Npoi(workbook, orders, stream);
        workbook.Dispose();
    }

    private static void Npoi(IWorkbook workbook, List<Order> orders, Stream stream)
    {
        if (OperatingSystem.IsLinux())
        {
            // NPOI measures text with its default font, Calibri. Without it, NPOI takes any font, even one it cannot read.
            workbook.GetFontAt(0).FontName = "DejaVu Sans";
        }

        var sheet = workbook.CreateSheet("Orders");
        var font = workbook.CreateFont();
        font.IsBold = true;
        var bold = workbook.CreateCellStyle();
        bold.SetFont(font);
        var date = workbook.CreateCellStyle();
        date.DataFormat = workbook.CreateDataFormat().GetFormat(Order.DateFormat);

        var header = sheet.CreateRow(0);
        for (var i = 0; i < Order.Headers.Length; i++)
        {
            var cell = header.CreateCell(i);
            cell.SetCellValue(Order.Headers[i]);
            cell.CellStyle = bold;
        }

        var index = 0;
        foreach (var order in orders)
        {
            var row = sheet.CreateRow(++index);
            row.CreateCell(0).SetCellValue(order.Id);
            row.CreateCell(1).SetCellValue(order.Number);
            row.CreateCell(2).SetCellValue(order.Customer);
            row.CreateCell(3).SetCellValue(order.City);
            row.CreateCell(4).SetCellValue(order.Product);
            row.CreateCell(5).SetCellValue(order.Quantity);
            row.CreateCell(6).SetCellValue((double)order.Price);
            row.CreateCell(7).SetCellValue(order.Weight);
            row.CreateCell(8).SetCellValue(order.IsPaid);
            var cell = row.CreateCell(9);
            cell.SetCellValue(order.Date);
            cell.CellStyle = date;
        }

        workbook.Write(stream, leaveOpen: true);
    }
}
