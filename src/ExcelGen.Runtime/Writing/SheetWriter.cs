using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Writes the cells of one worksheet straight to XML. Settings must be made before the first cell, and
/// cells must be written from left to right and top to bottom.
/// </summary>
internal sealed class SheetWriter
{
    private const int MaximumRows = 1_048_576;
    private const int MaximumColumns = 16_384;
    private const int MaximumTextLength = 32_767;
    private const double MaximumColumnWidth = 255;

    // Filling larger gaps would make files too big.
    private const int MaximumFilledGap = 256;

    // Widths are stored in characters of the default font (7 pixels), including 5 pixels of padding.
    private const double CharacterPixels = 7;
    private const double PaddingPixels = 5;
    private const double DefaultWidth = 9.140625;

    private static readonly DateTime LeapYearBugEnd = new(1900, 3, 1, 0, 0, 0, DateTimeKind.Unspecified);

    private readonly ChunkedBuffer _buffer = new();
    private readonly StyleTable _styles;
    private StreamWriter? _writer;
    private SheetColumn?[] _columns = new SheetColumn?[16];
    private CellStyle _sheetStyle = CellStyle.Default;
    private int _sheetStyleIndex;
    private string? _headerFill;
    private int _lastHeaderColumn;
    private bool _autoSize;
    private bool _hasStarted;
    private int _row;
    private int _lastColumn;
    private string _rowName = string.Empty;

    public SheetWriter(string name, StyleTable styles)
    {
        Name = name;
        _styles = styles;
        _writer = new StreamWriter(_buffer, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 4096);
    }

    public string Name { get; }

    public SheetColumn ConfigureColumn(int column)
    {
        EnsureNotStarted();
        return GetColumn(column);
    }

    public void SetFont(string? name, double size)
    {
        EnsureNotStarted();
        var font = _sheetStyle.Font;
        _sheetStyle = _sheetStyle with
        {
            Font = font with
            {
                Name = string.IsNullOrEmpty(name) ? font.Name : name!,
                Size = size > 0 ? size : font.Size
            }
        };
    }

    public void SetWrap(bool wrap)
    {
        EnsureNotStarted();
        _sheetStyle = _sheetStyle with { Wrap = wrap };
    }

    public void SetHeaderFill(string argb, int lastColumn)
    {
        EnsureNotStarted();
        _headerFill = argb;
        _lastHeaderColumn = lastColumn;
    }

    public void EnableAutoSize()
    {
        EnsureNotStarted();
        _autoSize = true;
    }

    public void WriteHeader(int row, int column, string text)
    {
        // Columns skipped by explicit ordering still get the header color.
        if (_headerFill != null)
        {
            var next = row == _row ? _lastColumn + 1 : 1;
            for (; next < column && next <= _lastHeaderColumn; next++)
            {
                BeginCell(row, next, static target => target.HeaderStyle);
                _writer!.Write("\"/>");
            }
        }

        WriteText(BeginCell(row, column, static target => target.HeaderStyle), text, isHeader: true);
    }

    public void WriteText(int row, int column, string text) =>
        WriteText(BeginCell(row, column, static target => target.Style), text, isHeader: false);

    public void WriteNumber(int row, int column, double value, string text)
    {
        var target = BeginCell(row, column, static target => target.Style);
        WriteValue(text);
        if (ShouldMeasure(target))
            target.MeasureNumber(value, text);
    }

    public void WriteBoolean(int row, int column, bool value)
    {
        var target = BeginCell(row, column, static target => target.Style);
        _writer!.Write(value ? "\" t=\"b\"><v>1</v></c>" : "\" t=\"b\"><v>0</v></c>");
        if (ShouldMeasure(target))
            target.MeasureText(value ? "TRUE" : "FALSE", isHeader: false);
    }

    public void WriteDate(int row, int column, DateTime value)
    {
        var hasTime = value.TimeOfDay != TimeSpan.Zero;
        var target = hasTime
            ? BeginCell(row, column, static target => target.DateTimeStyle)
            : BeginCell(row, column, static target => target.DateStyle);
        var serial = value.ToOADate();
        // Excel wrongly treats 1900 as a leap year, so its serial numbers before March 1900 are one lower.
        // Dates before 1900 end up negative, which Excel shows as ####.
        if (value < LeapYearBugEnd)
            serial--;

        var text = serial.ToString("R", CultureInfo.InvariantCulture);
        WriteValue(text);
        if (ShouldMeasure(target))
            target.MeasureDate(serial, text, hasTime ? "00-00-0000 00:00" : "00-00-0000");
    }

    public void WriteTime(int row, int column, TimeSpan value)
    {
        var target = BeginCell(row, column, static target => target.TimeStyle);
        var text = value.TotalDays.ToString("R", CultureInfo.InvariantCulture);
        WriteValue(text);
        if (ShouldMeasure(target))
            target.MeasureDate(value.TotalDays, text, "000:00:00");
    }

    /// <summary>
    /// Finishes the row data. No cells can be written afterwards.
    /// </summary>
    public void Complete()
    {
        if (_writer == null)
            return;

        Start();
        if (_row > 0)
            _writer.Write("</row>");
        _writer.Dispose();
        _writer = null;
    }

    public void Write(StreamWriter writer)
    {
        writer.Write($"<worksheet xmlns=\"{WorkbookPackage.MainNamespace}\"><sheetFormatPr defaultRowHeight=\"15\"/>");
        WriteColumns(writer);
        writer.Write("<sheetData>");
        writer.Flush();
        _buffer.WriteTo(writer.BaseStream);
        writer.Write("</sheetData></worksheet>");
    }

    private void WriteColumns(StreamWriter writer)
    {
        var lastColumn = Array.FindLastIndex(_columns, static column => column != null);
        var coversWholeSheet = _sheetStyleIndex != 0;
        if (lastColumn < 0 && !coversWholeSheet)
            return;

        writer.Write("<cols>");
        for (var index = 1; index <= lastColumn; index++)
        {
            var column = _columns[index];
            WriteColumn(
                writer,
                index,
                index,
                column == null ? null : GetStoredWidth(column),
                column?.Style ?? _sheetStyleIndex,
                column is { IsHidden: true });
        }

        // The sheet-wide font and wrapping also apply to columns that are not generated.
        if (coversWholeSheet && lastColumn < MaximumColumns)
            WriteColumn(writer, Math.Max(lastColumn, 0) + 1, MaximumColumns, width: null, _sheetStyleIndex, isHidden: false);
        writer.Write("</cols>");
    }

    private static void WriteColumn(StreamWriter writer, int first, int last, double? width, int style, bool isHidden)
    {
        writer.Write(FormattableString.Invariant(
            $"<col min=\"{first}\" max=\"{last}\" width=\"{width ?? DefaultWidth}\" style=\"{style}\""));
        if (isHidden)
            writer.Write(" hidden=\"1\"");
        writer.Write(width == null ? "/>" : " customWidth=\"1\"/>");
    }

    private double? GetStoredWidth(SheetColumn column)
    {
        double pixels;
        if (column.Width is { } width)
            pixels = width * CharacterPixels + PaddingPixels;
        else if (column.WidestPixels > 0)
            pixels = Math.Ceiling(column.WidestPixels) + PaddingPixels;
        else
            return null;

        return Math.Min(Math.Truncate(pixels / CharacterPixels * 256) / 256, MaximumColumnWidth);
    }

    private SheetColumn BeginCell(int row, int column, Func<SheetColumn, int> getStyle)
    {
        if (_writer == null)
            throw new InvalidOperationException($"Sheet '{Name}' has been saved and can no longer be changed.");

        Start();
        if (row != _row)
            BeginRow(row);
        else if (column <= _lastColumn)
            throw new InvalidOperationException("Cells must be written from left to right.");

        var target = GetColumn(column);
        // A cell without a reference follows the previous one, which makes files smaller and faster to write.
        // Gaps get empty cells, because some readers ignore references when other cells do not have them.
        if (column - _lastColumn <= MaximumFilledGap)
        {
            for (var skipped = _lastColumn + 1; skipped < column; skipped++)
                WriteEmptyCell(skipped);
            _writer.Write("<c s=\"");
        }
        else
        {
            _writer.Write("<c r=\"");
            _writer.Write(target.Name);
            _writer.Write(_rowName);
            _writer.Write("\" s=\"");
        }

        _lastColumn = column;
        _writer.Write(GetNumberText(getStyle(target)));
        return target;
    }

    private void WriteEmptyCell(int column)
    {
        var style = column < _columns.Length && _columns[column] is { } target ? target.Style : _sheetStyleIndex;
        _writer!.Write("<c s=\"");
        _writer.Write(GetNumberText(style));
        _writer.Write("\"/>");
    }

    private void BeginRow(int row)
    {
        if (row < _row || row < 1)
            throw new InvalidOperationException("Rows must be written from top to bottom.");
        if (row > MaximumRows)
            throw new InvalidOperationException($"Sheet '{Name}' has more rows than the 1,048,576 Excel supports.");

        _writer!.Write(_row > 0 ? "</row><row r=\"" : "<row r=\"");
        _row = row;
        _lastColumn = 0;
        _rowName = row.ToString(CultureInfo.InvariantCulture);
        _writer.Write(_rowName);
        _writer.Write("\">");
    }

    private void WriteValue(string text)
    {
        _writer!.Write("\"><v>");
        _writer.Write(text);
        _writer.Write("</v></c>");
    }

    private void WriteText(SheetColumn target, string text, bool isHeader)
    {
        if (text.Length > MaximumTextLength)
            throw new ArgumentException("Excel cells can hold at most 32,767 characters.", nameof(text));

        _writer!.Write("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">");
        XmlText.Write(_writer, text);
        _writer.Write("</t></is></c>");
        if (ShouldMeasure(target))
            target.MeasureText(text, isHeader);
    }

    private bool ShouldMeasure(SheetColumn column) => _autoSize && column.Width == null;

    private void Start()
    {
        if (_hasStarted)
            return;

        _hasStarted = true;
        _sheetStyleIndex = _styles.GetIndex(_sheetStyle);
        foreach (var column in _columns)
            column?.ResolveStyles(_sheetStyle, _headerFill, _styles);
    }

    private SheetColumn GetColumn(int index)
    {
        if (index is < 1 or > MaximumColumns)
            throw new ArgumentOutOfRangeException(nameof(index), index, "Excel supports columns 1 to 16,384.");

        if (index >= _columns.Length)
            Array.Resize(ref _columns, Math.Max(index + 1, _columns.Length * 2));

        if (_columns[index] is { } existing)
            return existing;

        var column = new SheetColumn(index);
        _columns[index] = column;
        if (_hasStarted)
            column.ResolveStyles(_sheetStyle, _headerFill, _styles);
        return column;
    }

    private void EnsureNotStarted()
    {
        if (_hasStarted)
            throw new InvalidOperationException("Worksheet and column settings must be made before writing cells.");
    }

    private static readonly string[] SmallNumbers = CreateSmallNumbers();

    // Style indexes repeat for every cell, so avoid formatting them each time.
    private static string GetNumberText(int value) =>
        value < SmallNumbers.Length ? SmallNumbers[value] : value.ToString(CultureInfo.InvariantCulture);

    private static string[] CreateSmallNumbers()
    {
        var numbers = new string[256];
        for (var index = 0; index < numbers.Length; index++)
            numbers[index] = index.ToString(CultureInfo.InvariantCulture);
        return numbers;
    }
}
