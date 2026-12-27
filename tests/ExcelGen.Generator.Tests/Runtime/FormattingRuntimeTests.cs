using ClosedXML.Excel;
using ExcelGen;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public class FormattingRuntimeTests
{
    [Fact]
    public void Worksheet_and_column_styles_apply_to_written_and_empty_cells()
    {
        var workbook = ExcelFile.Create("People", worksheet =>
        {
            ExcelGenRuntime.SetWorksheetWrapText(worksheet, ExcelWrapText.Wrap);
            ExcelGenRuntime.SetColumnWrapText(worksheet, 1, ExcelWrapText.None);
            ExcelGenRuntime.SetColumnHorizontalAlignment(worksheet, 1, ExcelHorizontalAlignment.CenterContinuous);
            ExcelGenRuntime.SetColumnVerticalAlignment(worksheet, 1, ExcelVerticalAlignment.Distributed);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "Written");
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, "Worksheet default");
        });

        using var reopened = Open(workbook);
        var sheet = reopened.Worksheet("People");

        Assert.False(sheet.Cell(1, 1).Style.Alignment.WrapText);
        Assert.False(sheet.Cell(2, 1).Style.Alignment.WrapText);
        Assert.True(sheet.Cell(1, 2).Style.Alignment.WrapText);
        Assert.True(sheet.Cell(5, 50).Style.Alignment.WrapText);
        Assert.Equal(XLAlignmentHorizontalValues.CenterContinuous, sheet.Cell(1, 1).Style.Alignment.Horizontal);
        Assert.Equal(XLAlignmentHorizontalValues.CenterContinuous, sheet.Cell(2, 1).Style.Alignment.Horizontal);
        Assert.Equal(XLAlignmentVerticalValues.Distributed, sheet.Cell(1, 1).Style.Alignment.Vertical);
        Assert.Equal(XLAlignmentVerticalValues.Distributed, sheet.Cell(2, 1).Style.Alignment.Vertical);
    }

    [Fact]
    public void Column_number_format_applies_to_cells_written_later()
    {
        var workbook = ExcelFile.Create("People", worksheet =>
        {
            ExcelGenRuntime.SetColumnNumberFormat(worksheet, 1, "dd-MM-yyyy");
            ExcelGenRuntime.SetHeaderCell(worksheet, 1, 1, "BirthDate");
            ExcelGenRuntime.SetCellValue(worksheet, 2, 1, new DateTime(1985, 1, 2));
        });

        using var reopened = Open(workbook);
        var sheet = reopened.Worksheet("People");

        Assert.Equal("BirthDate", sheet.Cell(1, 1).GetString());
        Assert.Equal(0, sheet.Cell(1, 1).Style.NumberFormat.NumberFormatId);
        Assert.True(sheet.Cell(1, 1).Style.Font.Bold);
        Assert.Equal("dd-MM-yyyy", sheet.Cell(2, 1).Style.NumberFormat.Format);
        Assert.Equal(new DateTime(1985, 1, 2), sheet.Cell(2, 1).GetDateTime());
    }

    [Fact]
    public void Visibility_and_explicit_width_are_preserved_after_auto_sizing()
    {
        var workbook = ExcelFile.Create("People", worksheet =>
        {
            ExcelGenRuntime.EnableColumnAutoSize(worksheet);
            ExcelGenRuntime.SetColumnWidth(worksheet, 1, 27.5);
            ExcelGenRuntime.SetColumnHidden(worksheet, 1, true);
            ExcelGenRuntime.SetColumnHidden(worksheet, 2, true);
            ExcelGenRuntime.SetColumnHidden(worksheet, 2, false);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "Content wide enough to auto-size");
        });

        using var reopened = Open(workbook);
        var sheet = reopened.Worksheet("People");

        Assert.InRange(sheet.Column(1).Width, 27.49, 27.51);
        Assert.True(sheet.Column(1).IsHidden);
        Assert.False(sheet.Column(2).IsHidden);
    }

    [Fact]
    public void Runtime_rejects_invalid_formatting_values()
    {
        var workbook = ExcelFile.Create("People", worksheet =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ExcelGenRuntime.SetWorksheetWrapText(worksheet, (ExcelWrapText)2));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ExcelGenRuntime.SetColumnWrapText(worksheet, 1, (ExcelWrapText)2));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ExcelGenRuntime.SetColumnHorizontalAlignment(worksheet, 1, (ExcelHorizontalAlignment)8));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ExcelGenRuntime.SetColumnVerticalAlignment(worksheet, 1, (ExcelVerticalAlignment)5));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "checked");
        });

        // The sheet is written on save, so make sure the checks above have run.
        using var reopened = Open(workbook);
        Assert.Equal("checked", reopened.Worksheet("People").Cell(1, 1).GetString());
    }

    private static XLWorkbook Open(ExcelWorkbook workbook) => ExcelFile.Open(workbook);
}
