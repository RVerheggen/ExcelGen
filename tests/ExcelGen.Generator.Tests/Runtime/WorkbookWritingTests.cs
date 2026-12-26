using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClosedXML.Excel;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public class WorkbookWritingTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" spaces ")]
    [InlineData("a\nb\tc")]
    [InlineData("<&>\"'")]
    [InlineData("'quoted")]
    [InlineData("=1+1")]
    [InlineData("control \u0001 and \uFFFF")]
    [InlineData("_x0041_ stays literal")]
    [InlineData("_x00")]
    [InlineData("\u00E9moji \uD83D\uDE00 \u6F22\u5B57")]
    public void Text_round_trips(string text)
    {
        Assert.Equal(text, WriteAndReadText(text));
    }

    [Fact]
    public void Windows_line_breaks_are_stored_as_line_feeds()
    {
        Assert.Equal("a\nb\nc", WriteAndReadText("a\r\nb\rc"));
    }

    // Decodes the text like Excel does; ClosedXML does not decode _xHHHH_ here and changes line breaks.
    private static string WriteAndReadText(string text)
    {
        var workbook = ExcelFile.Create("Data", worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, text));
        using var file = ExcelFile.Open(workbook);
        Assert.Equal(XLDataType.Text, file.Worksheet(1).Cell(1, 1).DataType);

        var sheet = XDocument.Parse(ReadEntry(workbook, "xl/worksheets/sheet1.xml"));
        return Regex.Replace(
            sheet.Descendants().Single(static element => element.Name.LocalName is "t" or "v").Value,
            "_x([0-9A-Fa-f]{4})_",
            static match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString(),
            RegexOptions.None,
            TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Numbers_booleans_and_enums_use_native_cell_types_in_any_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
        try
        {
            using var file = Write(worksheet =>
            {
                ExcelGenRuntime.SetCellValue(worksheet, 1, 1, 42);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 2, -1234.5m);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 3, 0.1f);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 4, 1.5e300);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 5, true);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 6, DayOfWeek.Friday);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 7, (byte?)7);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 8, (object)'A');
                ExcelGenRuntime.SetCellValue(worksheet, 1, 9, (object)5UL);
            });
            var row = file.Worksheet(1).Row(1);

            Assert.Equal(42, row.Cell(1).GetDouble());
            Assert.Equal(-1234.5, row.Cell(2).GetDouble());
            Assert.Equal(0.1, row.Cell(3).GetDouble());
            Assert.Equal(1.5e300, row.Cell(4).GetDouble());
            Assert.True(row.Cell(5).GetBoolean());
            Assert.Equal("Friday", row.Cell(6).GetString());
            Assert.Equal(7, row.Cell(7).GetDouble());
            Assert.Equal("A", row.Cell(8).GetString());
            Assert.Equal(5, row.Cell(9).GetDouble());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("1900-01-15", 15, 14)]
    [InlineData("1900-02-28", 59, 14)]
    [InlineData("1900-03-01", 61, 14)]
    [InlineData("2020-01-02", 43832, 14)]
    [InlineData("2020-01-02T12:00:00", 43832.5, 22)]
    public void Dates_use_excel_serial_numbers_and_a_default_format(string date, double serial, int format)
    {
        var workbook = ExcelFile.Create(
            "Data",
            worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, DateTime.Parse(date, CultureInfo.InvariantCulture)));

        using var file = ExcelFile.Open(workbook);
        Assert.Equal(format, file.Worksheet(1).Cell(1, 1).Style.NumberFormat.NumberFormatId);
        Assert.Contains(
            $"<v>{serial.ToString(CultureInfo.InvariantCulture)}</v>",
            ReadEntry(workbook, "xl/worksheets/sheet1.xml"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Null_values_leave_cells_empty()
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, (string?)null);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, (int?)null);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 3, "after");
        });

        Assert.True(file.Worksheet(1).Cell(1, 1).IsEmpty());
        Assert.True(file.Worksheet(1).Cell(1, 2).IsEmpty());
        Assert.Equal("after", file.Worksheet(1).Cell(1, 3).GetString());
    }

    [Fact]
    public void Header_color_covers_order_gaps()
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetHeaderBackgroundColor(worksheet, 10, 20, 30, 3);
            ExcelGenRuntime.SetHeaderCell(worksheet, 1, 1, "A");
            ExcelGenRuntime.SetHeaderCell(worksheet, 1, 3, "C");
        });

        var expected = XLColor.FromArgb(10, 20, 30);
        Assert.All(Enumerable.Range(1, 3), column =>
            Assert.Equal(expected, file.Worksheet(1).Cell(1, column).Style.Fill.BackgroundColor));
        Assert.NotEqual(expected, file.Worksheet(1).Cell(1, 4).Style.Fill.BackgroundColor);
    }

    [Fact]
    public void Moments_with_an_offset_stored_as_objects_keep_their_own_date_and_time()
    {
        using var file = Write(worksheet => ExcelGenRuntime.SetCellValue(
            worksheet, 1, 1, (object)new DateTimeOffset(2024, 12, 24, 14, 0, 0, TimeSpan.FromHours(2))));

        Assert.Equal(new DateTime(2024, 12, 24, 14, 0, 0), file.Worksheet(1).Cell(1, 1).GetDateTime());
    }

    [Fact]
    public void Dates_and_times_of_day_stored_as_objects_stay_dates_and_times()
    {
        var framework = typeof(ExcelGenRuntime).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
        Assert.SkipWhen(
            framework.StartsWith(".NETStandard", StringComparison.Ordinal),
            "The build for older frameworks does not know these types.");

        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, (object)new DateOnly(2024, 12, 24));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, (object)new TimeOnly(12, 0));
        });

        var sheet = file.Worksheet(1);
        Assert.Equal(new DateTime(2024, 12, 24), sheet.Cell(1, 1).GetDateTime());
        Assert.Equal(0.5, sheet.Cell(1, 2).Value.GetUnifiedNumber());
        Assert.Equal(21, sheet.Cell(1, 2).Style.NumberFormat.NumberFormatId);
    }

    [Theory]
    [InlineData("https://example.com/a?b=1&c=%20d", "HYPERLINK(\"https://example.com/a?b=1&c=%20d\")")]
    [InlineData("mailto:info@example.com", "HYPERLINK(\"mailto:info@example.com\")")]
    [InlineData("https://example.com/Café bar", "HYPERLINK(\"https://example.com/Caf%C3%A9%20bar\",\"https://example.com/Café bar\")")]
    [InlineData("https://example.com/\")&A1&(\"", "HYPERLINK(\"https://example.com/%22)&A1&(%22\",\"https://example.com/\"\")&A1&(\"\"\")")]
    public void Web_and_email_addresses_can_be_clicked(string address, string formula)
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetLink(worksheet, 1, 1, new Uri(address));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, (object)new Uri(address));
            ExcelGenRuntime.SetLink(worksheet, 1, 3, null);
        });

        var sheet = file.Worksheet(1);
        foreach (var cell in new[] { sheet.Cell(1, 1), sheet.Cell(1, 2) })
        {
            Assert.Equal(formula, cell.FormulaA1);
            Assert.Equal(address, cell.CachedValue.GetText());
            Assert.Equal(XLFontUnderlineValues.Single, cell.Style.Font.Underline);
        }

        Assert.True(sheet.Cell(1, 3).IsEmpty());
    }

    [Theory]
    [InlineData("/orders/1")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData(@"\\server\share\file.docx")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    public void Other_addresses_are_written_as_text(string address)
    {
        using var file = Write(worksheet => ExcelGenRuntime.SetLink(worksheet, 1, 1, new Uri(address, UriKind.RelativeOrAbsolute)));

        var cell = file.Worksheet(1).Cell(1, 1);
        Assert.False(cell.HasFormula);
        Assert.Equal(address, cell.GetString());
        Assert.Equal(XLFontUnderlineValues.None, cell.Style.Font.Underline);
    }

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void Only_addresses_that_fit_in_a_formula_can_be_clicked(int length, bool isLink)
    {
        var address = "https://example.com/".PadRight(length, 'a');
        using var file = Write(worksheet => ExcelGenRuntime.SetLink(worksheet, 1, 1, new Uri(address)));

        Assert.Equal(isLink, file.Worksheet(1).Cell(1, 1).HasFormula);
    }

    [Fact]
    public void Checkboxes_are_described_in_an_extra_part()
    {
        var workbook = ExcelFile.Create("Sheet", worksheet =>
        {
            ExcelGenRuntime.SetCheckbox(worksheet, 1, 1, true);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, true);
            ExcelGenRuntime.SetCheckbox(worksheet, 1, 3, null);
        });
        ExcelGenRuntime.EnableCheckboxes(workbook);
        using (ExcelFile.Open(workbook))
        {
        }

        using var archive = new ZipArchive(new MemoryStream(workbook.ToByteArray()));
        Assert.Contains("type=\"Checkbox\"", Read("xl/featurePropertyBag/featurePropertyBag.xml"), StringComparison.Ordinal);
        Assert.Contains("/xl/featurePropertyBag/featurePropertyBag.xml", Read("[Content_Types].xml"), StringComparison.Ordinal);
        Assert.Contains("featurePropertyBag/featurePropertyBag.xml", Read("xl/_rels/workbook.xml.rels"), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(Read("xl/styles.xml"), "xfComplement i=", RegexOptions.None, TimeSpan.FromSeconds(1)));
        Assert.Matches("<c s=\"[0-9]+\" t=\"b\"><v>1</v></c><c t=\"b\"><v>1</v></c></row>", Read("xl/worksheets/sheet1.xml"));

        string Read(string name)
        {
            using var reader = new StreamReader(archive.GetEntry(name)!.Open());
            return reader.ReadToEnd();
        }
    }

    [Fact]
    public void Files_without_checkboxes_have_no_extra_part()
    {
        var workbook = ExcelFile.Create("Sheet", static worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, true));

        using var archive = new ZipArchive(new MemoryStream(workbook.ToByteArray()));
        Assert.DoesNotContain(archive.Entries, static entry => entry.FullName.Contains("featurePropertyBag", StringComparison.Ordinal));
    }

    [Fact]
    public void Checkboxes_must_be_enabled_for_the_workbook()
    {
        var workbook = ExcelFile.Create("Sheet", static worksheet => ExcelGenRuntime.SetCheckbox(worksheet, 1, 1, true));

        var exception = Assert.Throws<InvalidOperationException>(() => workbook.ToByteArray());
        Assert.Contains("EnableCheckboxes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Times_are_written_as_elapsed_time()
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetColumnNumberFormat(worksheet, 2, "[mm]:ss");
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, new TimeSpan(26, 30, 15));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, TimeSpan.FromMinutes(90));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 3, (TimeSpan?)null);
        });

        var sheet = file.Worksheet(1);
        Assert.Equal(new TimeSpan(26, 30, 15), sheet.Cell(1, 1).GetTimeSpan());
        Assert.Equal(46, sheet.Cell(1, 1).Style.NumberFormat.NumberFormatId);
        Assert.Equal("[mm]:ss", sheet.Cell(1, 2).Style.NumberFormat.Format);
        Assert.True(sheet.Cell(1, 3).IsEmpty());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[h]:mm")]
    [InlineData("[mm]:ss")]
    public void Auto_size_makes_room_for_long_times(string? format)
    {
        Assert.True(GetWidth(TimeSpan.FromHours(5000)) > GetWidth(TimeSpan.FromHours(5)));

        double GetWidth(TimeSpan value)
        {
            using var file = Write(worksheet =>
            {
                ExcelGenRuntime.EnableColumnAutoSize(worksheet);
                if (format != null)
                    ExcelGenRuntime.SetColumnNumberFormat(worksheet, 1, format);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 1, value);
            });
            return file.Worksheet(1).Column(1).Width;
        }
    }

    [Fact]
    public void Auto_size_follows_the_widest_cell_as_displayed()
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.EnableColumnAutoSize(worksheet);
            ExcelGenRuntime.SetColumnNumberFormat(worksheet, 3, "#,##0.00");
            ExcelGenRuntime.SetColumnNumberFormat(worksheet, 4, "dddd d mmmm yyyy");
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "1234567890");
            ExcelGenRuntime.SetCellValue(worksheet, 1, 2, 1 / 3d);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 3, 1234567);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 4, new DateTime(2020, 9, 2));
            ExcelGenRuntime.SetCellValue(worksheet, 1, 5, new string('x', 1000));
            ExcelGenRuntime.SetCellValue(worksheet, 2, 1, "1");
        });
        var sheet = file.Worksheet(1);

        Assert.InRange(sheet.Column(1).Width, 10, 11.5);
        Assert.InRange(sheet.Column(2).Width, 10, 12.5);
        Assert.InRange(sheet.Column(3).Width, 11, 13);
        Assert.InRange(sheet.Column(4).Width, 23, 30);
        Assert.InRange(sheet.Column(5).Width, 250, 255);
    }

    // Expected widths are what Excel's own AutoFit needs for this number, so narrower would show ####.
    [Theory]
    [InlineData("Calibri", 11, 11.4)]
    [InlineData("Arial", 10, 11.6)]
    [InlineData("Calibri", 14, 16.0)]
    [InlineData("Verdana", 11, 16.3)]
    [InlineData("Consolas", 11, 14.8)]
    public void Auto_size_leaves_enough_room_for_numbers_in_common_fonts(string font, double size, double needed)
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetDefaultFont(worksheet, font, size);
            ExcelGenRuntime.EnableColumnAutoSize(worksheet);
            ExcelGenRuntime.SetColumnNumberFormat(worksheet, 1, "#,##0.00");
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, -1234567.891m);
        });

        Assert.InRange(file.Worksheet(1).Column(1).Width, needed, needed * 1.15);
    }

    [Fact]
    public void Columns_beyond_z_and_many_rows_are_addressed_correctly()
    {
        using var file = Write(worksheet =>
        {
            for (var row = 1; row <= 3000; row++)
            {
                ExcelGenRuntime.SetCellValue(worksheet, row, 1, row);
                ExcelGenRuntime.SetCellValue(worksheet, row, 703, $"Row {row}");
            }
        });

        Assert.Equal(3000, file.Worksheet(1).Cell("A3000").GetDouble());
        Assert.Equal("Row 3000", file.Worksheet(1).Cell("AAA3000").GetString());
    }

    [Fact]
    public void Workbook_can_be_saved_again_after_adding_a_sheet()
    {
        var workbook = ExcelFile.Create("First", worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "1"));
        using var before = ExcelFile.Open(workbook);
        ExcelFile.AddSheet(workbook, "A&B <x>", worksheet =>
        {
            ExcelGenRuntime.SetDefaultFont(worksheet, "Arial", 14);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "2");
        });
        using var after = ExcelFile.Open(workbook);

        Assert.Single(before.Worksheets);
        Assert.Equal("1", after.Worksheet("First").Cell(1, 1).GetString());
        Assert.Equal("2", after.Worksheet("A&B <x>").Cell(1, 1).GetString());
        Assert.Equal("Arial", after.Worksheet("A&B <x>").Cell(1, 1).Style.Font.FontName);
    }

    [Fact]
    public void Saves_to_a_non_seekable_stream_and_leaves_it_open()
    {
        var workbook = ExcelFile.Create("Data", worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "x"));
        using var inner = new MemoryStream();
        using var stream = new WriteOnlyStream(inner);

        workbook.SaveTo(stream);
        Assert.True(stream.CanWrite);
        using var file = new XLWorkbook(new MemoryStream(inner.ToArray()));
        Assert.Equal("x", file.Worksheet(1).Cell(1, 1).GetString());
    }

    // Used as is by generated code, so an export without automatic sizing can still show its dates.
    [Theory]
    [InlineData("Calibri", 11, null, false, true)]
    [InlineData("Verdana", 14, null, false, true)]
    [InlineData("Calibri", 11, "dddd d mmmm yyyy", false, true)]
    [InlineData("Calibri", 11, "yyyy", false, false)]
    [InlineData("Calibri", 11, "General", false, false)]
    [InlineData("Calibri", 11, null, true, false)]
    [InlineData("Calibri", 20, null, true, true)]
    public void Date_columns_get_a_width_when_the_normal_one_is_too_narrow(
        string font, double size, string? format, bool isElapsedTime, bool isWider)
    {
        using var file = Write(worksheet =>
        {
            ExcelGenRuntime.SetDefaultFont(worksheet, font, size);
            if (format != null)
                ExcelGenRuntime.SetColumnNumberFormat(worksheet, 1, format);
            ExcelGenRuntime.ReserveDateWidth(worksheet, 1, isElapsedTime);
            ExcelGenRuntime.ReserveDateWidth(worksheet, 2, isElapsedTime);
            ExcelGenRuntime.SetColumnWidth(worksheet, 2, 5);
            ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "x");
        });

        Assert.Equal(isWider, file.Worksheet(1).Column(1).Width > 9.2);
        Assert.InRange(file.Worksheet(1).Column(2).Width, 4.9, 5.8);
    }

    [Theory]
    [InlineData(9.999, "0.00", 10.0, "0.00")]
    [InlineData(0.9999, "0%", 1.0, "0%")]
    [InlineData(999.9999, "#,##0.0", 1000.0, "#,##0.0")]
    public void Auto_size_measures_numbers_as_excel_rounds_them(double value, string format, double rounded, string roundedFormat)
    {
        Assert.Equal(Width(rounded, roundedFormat), Width(value, format));

        static double Width(double number, string numberFormat)
        {
            using var file = Write(worksheet =>
            {
                ExcelGenRuntime.EnableColumnAutoSize(worksheet);
                ExcelGenRuntime.SetColumnNumberFormat(worksheet, 1, numberFormat);
                ExcelGenRuntime.SetCellValue(worksheet, 1, 1, number);
            });
            return file.Worksheet(1).Column(1).Width;
        }
    }

    [Theory]
    [InlineData("0001-01-01")]
    [InlineData("0050-06-15T13:30:00")]
    [InlineData("0099-12-31")]
    public void Very_old_dates_do_not_stop_the_export(string date)
    {
        var workbook = ExcelFile.Create(
            "Data",
            worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, DateTime.Parse(date, CultureInfo.InvariantCulture)));

        Assert.Contains("<v>-", ReadEntry(workbook, "xl/worksheets/sheet1.xml"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("'a")]
    [InlineData(" ")]
    [InlineData("12345678901234567890123456789012")]
    [InlineData("DATA")]
    public void Rejects_invalid_or_duplicate_sheet_names(string name)
    {
        var workbook = ExcelFile.Create("Data", static _ => { });

        Assert.Throws<ArgumentException>(() => ExcelFile.AddSheet(workbook, name, static _ => { }));
    }

    [Fact]
    public void Rejects_content_excel_cannot_store()
    {
        Assert.Throws<InvalidOperationException>(() => WorkbookFactory.Create().ToByteArray());

        AssertRejects<ArgumentException>(worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, double.NaN));
        AssertRejects<ArgumentException>(worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, new string('x', 32768)));
        AssertRejects<ArgumentOutOfRangeException>(worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 16385, "x"));
        AssertRejects<InvalidOperationException>(worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1048577, 1, "x"));
    }

    [Fact]
    public void Rejects_out_of_order_use()
    {
        ExcelWorksheet? saved = null;
        var workbook = ExcelFile.Create("Data", worksheet =>
        {
            saved = worksheet;
            ExcelGenRuntime.SetCellValue(worksheet, 2, 2, "x");

            Assert.Throws<InvalidOperationException>(() => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "x"));
            Assert.Throws<InvalidOperationException>(() => ExcelGenRuntime.SetCellValue(worksheet, 2, 2, "x"));
            Assert.Throws<InvalidOperationException>(() => ExcelGenRuntime.SetColumnWidth(worksheet, 1, 10));
        });

        workbook.ToByteArray();
        Assert.Throws<InvalidOperationException>(() => ExcelGenRuntime.SetCellValue(saved!, 2, 3, "x"));
        Assert.Throws<InvalidOperationException>(() => ExcelGenRuntime.SetCellValue(saved!, 3, 1, "x"));
    }

    [Fact]
    public void Small_gaps_are_filled_and_large_gaps_use_a_reference()
    {
        var workbook = ExcelFile.Create("Data", worksheet =>
        {
            foreach (var (row, column) in new[] { (1, 1), (1, 2), (1, 4), (1, 300), (1, 301), (3, 2) })
                ExcelGenRuntime.SetCellValue(worksheet, row, column, $"{row}-{column}");
        });

        var sheet = XDocument.Parse(ReadEntry(workbook, "xl/worksheets/sheet1.xml"));
        Assert.Equal(
            [("", "1-1"), ("", "1-2"), ("", ""), ("", "1-4"), ("KM1", ""), ("", "1-300"), ("", "1-301"), ("", ""), ("", "3-2")],
            sheet.Descendants()
                .Where(static element => element.Name.LocalName == "c")
                .Select(static cell => ((string?)cell.Attribute("r") ?? "", cell.Value)));

        using var file = ExcelFile.Open(workbook);
        Assert.Equal(
            ["A1=1-1", "B1=1-2", "D1=1-4", "KN1=1-300", "KO1=1-301", "B3=3-2"],
            file.Worksheet(1).CellsUsed().Select(static cell => $"{cell.Address}={cell.GetText()}"));
    }

    [Fact]
    public void Long_text_with_surrogates_is_not_damaged_at_buffer_boundaries()
    {
        var text = "x" + string.Concat(Enumerable.Repeat("\uD83D\uDE00", 16_383));
        Assert.Equal(text, WriteAndReadText(text));
    }

    private static XLWorkbook Write(Action<ExcelWorksheet> write) => ExcelFile.Open(ExcelFile.Create("Data", write));

    private static void AssertRejects<TException>(Action<ExcelWorksheet> write)
        where TException : Exception =>
        Assert.Throws<TException>(() => ExcelFile.Create("Data", write).ToByteArray());

    private static string ReadEntry(ExcelWorkbook workbook, string name)
    {
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(workbook.ToByteArray()));
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private sealed class WriteOnlyStream(Stream inner) : Stream
    {
        private bool _isDisposed;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !_isDisposed;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _isDisposed = true;
            base.Dispose(disposing);
        }
    }
}
