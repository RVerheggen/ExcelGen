using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

internal static class ExcelFile
{
    /// <summary>Creates a workbook with one sheet, written by <paramref name="write"/> each time it is saved.</summary>
    public static ExcelWorkbook Create(string name, Action<ExcelWorksheet> write)
    {
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, name, write);
        return workbook;
    }

    public static void AddSheet(ExcelWorkbook workbook, string name, Action<ExcelWorksheet> write) =>
        ExcelGenRuntime.AddSheet<int>(workbook, name, [], (worksheet, _) => write(worksheet));

    /// <summary>
    /// Validates the saved file against the Open XML schema, then opens it with an independent reader.
    /// </summary>
    public static XLWorkbook Open(ExcelWorkbook workbook)
    {
        var bytes = workbook.ToByteArray();
        using (var document = SpreadsheetDocument.Open(new MemoryStream(bytes), isEditable: false))
        {
            var errors = new OpenXmlValidator()
                .Validate(document, TestContext.Current.CancellationToken)
                .Select(static error => $"{error.Path?.XPath}: {error.Description}");
            Assert.Empty(errors);
        }

        return new XLWorkbook(new MemoryStream(bytes));
    }
}
