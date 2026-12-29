using System;
using System.IO;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Writes one worksheet straight to its place in the file. Settings must be made before the first cell, and
/// cells must be written from left to right and top to bottom.
/// </summary>
/// <remarks>
/// Column widths come before the rows in the file, so automatic sizing needs to see all cells first. When the
/// data can be read twice, the first pass only measures. Otherwise the rows are buffered.
/// </remarks>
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

    // The lengths of "<v>" and "<v>1</v></c>", with which cells start or end.
    private const int ValueStartLength = 3;
    private const int BooleanValueLength = 12;

    // The filter button covers the right side of the header, including some space next to it.
    private const double FilterButtonPixels = 18;

    // Excel translates TRUE and FALSE, for example to ONWAAR or VERDADEIRO, and shows #### when they do not fit.
    private const string LongestBoolean = "VERDADEIRO";

    private static readonly DateTime LeapYearBugEnd = new(1900, 3, 1, 0, 0, 0, DateTimeKind.Unspecified);
    private static readonly long SerialZeroDay = new DateTime(1899, 12, 30, 0, 0, 0, DateTimeKind.Unspecified).Ticks / TimeSpan.TicksPerDay;

    private static readonly byte[] FirstRowStart = Encoding.ASCII.GetBytes("<row r=\"");
    private static readonly byte[] NextRowStart = Encoding.ASCII.GetBytes("</row><row r=\"");
    private static readonly byte[] RowStartEnd = Encoding.ASCII.GetBytes("\">");
    private static readonly byte[] ValueEnd = Encoding.ASCII.GetBytes("</v></c>");
    private static readonly byte[] LinkTextSeparator = Encoding.ASCII.GetBytes("\",\"");
    private static readonly byte[] LinkFormulaEnd = Encoding.ASCII.GetBytes("\")</f><v>");
    private static readonly byte[] SpacedTextEnd = Encoding.ASCII.GetBytes("</t></is></c>");

    private readonly string _name;
    private readonly StyleTable _styles;
    private readonly Utf8Writer _writer;
    private readonly Stream _stream;
    private readonly bool _canReadTwice;
    private readonly SheetWriter? _measured;
    private ChunkedBuffer? _buffer;
    private SheetColumn?[] _columns = new SheetColumn?[16];
    private CellStyle _sheetStyle = CellStyle.Default;
    private int _sheetStyleIndex;
    private string? _headerFill;
    private string? _headerTextColor;
    private int _lastHeaderColumn;
    private int _lastFilledColumn;
    private bool _autoSize;
    private bool _freezeHeader;
    private int _firstFilterColumn;
    private int _lastFilterColumn;
    private bool _isMeasuring;
    private bool _hasStarted;
    private bool _isCompleted;
    private int _row;
    private int _lastColumn;
    private int _totalsRow;

    public SheetWriter(
        string name,
        StyleTable styles,
        Utf8Writer writer,
        Stream stream,
        bool canReadTwice,
        SheetWriter? measured)
    {
        _name = name;
        _styles = styles;
        _writer = writer;
        _stream = stream;
        _canReadTwice = canReadTwice;
        _measured = measured;
    }

    /// <summary>Whether nothing was written yet, because the column widths had to be measured first.</summary>
    public bool HasOnlyMeasured { get; private set; }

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

    public void SetHeaderTextColor(string argb)
    {
        EnsureNotStarted();
        _headerTextColor = argb;
    }

    public void SetColumnFill(int column, string argb)
    {
        ConfigureColumn(column).Fill = argb;
        _lastFilledColumn = Math.Max(_lastFilledColumn, column);
    }

    public void AddColumnStyle(int column, string? textColor, string? fill, bool isBold)
    {
        ConfigureColumn(column).AddVariant(textColor, fill, isBold);
        if (fill != null)
            _lastFilledColumn = Math.Max(_lastFilledColumn, column);
    }

    /// <summary>
    /// Replaces the column by its variant with another style, so that writing cells does not need to know about it.
    /// </summary>
    public void UseColumnStyle(int column, int style)
    {
        if (!_hasStarted)
            Start();

        _columns[column] = GetColumn(column).GetVariant(style);
    }

    public void EnableAutoSize()
    {
        EnsureNotStarted();
        _autoSize = true;
    }

    public void FreezeHeaderRow()
    {
        EnsureNotStarted();
        _freezeHeader = true;
    }

    public void EnableAutoFilter(int firstColumn, int lastColumn)
    {
        EnsureNotStarted();
        if (firstColumn < 1 || lastColumn < firstColumn || lastColumn > MaximumColumns)
            throw new ArgumentOutOfRangeException(nameof(lastColumn), lastColumn, "The filter needs columns between 1 and 16,384.");

        _firstFilterColumn = firstColumn;
        _lastFilterColumn = lastColumn;
    }

    public void WriteHeader(int row, int column, string text)
    {
        // Columns skipped by explicit ordering still get the header color.
        if (_headerFill != null)
        {
            var next = row == _row ? _lastColumn + 1 : 1;
            for (; next < column && next <= _lastHeaderColumn; next++)
                _writer.Write(BeginCell(row, next).Header.Empty);
        }

        var target = BeginCell(row, column);
        WriteText(target, target.Header, text, isBold: true);
        if (_lastFilterColumn > 0 && ShouldMeasure(target))
            target.MeasureHeaderWithButton(text, FilterButtonPixels);
    }

    public void WriteText(int row, int column, string text)
    {
        var target = BeginCell(row, column);
        target.Total?.Add();
        if (target.Formula != null)
            WriteFormulaText(target, text);
        else
            WriteText(target, target.Data, text, isBold: false);
    }

    public void WriteGuid(int row, int column, Guid value)
    {
        var target = BeginCell(row, column);
        target.Total?.Add();
        WriteStart(target, target.Data.Text);
        var length = _writer.Write(value);
        if (ShouldMeasure(target))
            target.MeasureLast(_writer, length);
        _writer.Write(ValueEnd);
    }

    public void WriteLink(int row, int column, Uri value)
    {
        var text = value.OriginalString;
        var address = LinkTarget.Get(value);
        var quotedText = text.IndexOf('"') < 0 ? text : text.Replace("\"", "\"\"");
        if (address == null || quotedText.Length > LinkTarget.MaximumLength)
        {
            WriteText(row, column, text);
            return;
        }

        var target = BeginCell(row, column);
        target.Total?.Add();
        _writer.Write(target.GetLink(_sheetStyle, _styles).Link);
        XmlText.Write(_writer, address);
        if (!ReferenceEquals(address, text))
        {
            _writer.Write(LinkTextSeparator);
            XmlText.Write(_writer, quotedText);
        }

        _writer.Write(LinkFormulaEnd);
        XmlText.Write(_writer, text);
        _writer.Write(ValueEnd);
        if (ShouldMeasure(target))
            target.MeasureText(text, isBold: false);
    }

    public void WriteNumber(int row, int column, long value)
    {
        var target = BeginNumber(row, column);
        EndNumber(target, value, _writer.Write(value));
    }

    public void WriteNumber(int row, int column, float value)
    {
        var target = BeginNumber(row, column);
        EndNumber(target, value, _writer.Write(value));
    }

    public void WriteNumber(int row, int column, double value)
    {
        var target = BeginNumber(row, column);
        EndNumber(target, value, _writer.Write(value));
    }

    public void WriteNumber(int row, int column, decimal value)
    {
        var target = BeginNumber(row, column);
        EndNumber(target, (double)value, _writer.Write(value));
    }

    public void WriteBoolean(int row, int column, bool value)
    {
        var target = BeginCell(row, column);
        WriteBoolean(target, target.Data, value);
    }

    public void WriteCheckbox(int row, int column, bool value)
    {
        var target = BeginCell(row, column);
        WriteBoolean(target, target.GetCheckbox(_sheetStyle, _styles), value);
    }

    public void WriteDate(int row, int column, DateTime value)
    {
        var target = BeginCell(row, column);
        var hasTime = value.Ticks % TimeSpan.TicksPerDay != 0;
        WriteStart(target, hasTime ? target.DateTime.Number : target.Date.Number);

        double serial;
        int length;
        if (value < LeapYearBugEnd)
        {
            // Excel wrongly treats 1900 as a leap year, so its serial numbers before March 1900 are one lower.
            // Dates before 1900 end up negative, which Excel shows as ####.
            // ToOADate does not support years before 100.
            serial = (value.Ticks - SerialZeroDay * TimeSpan.TicksPerDay) / (double)TimeSpan.TicksPerDay - 1;
            length = _writer.Write(serial);
        }
        else if (hasTime)
        {
            serial = value.ToOADate();
            length = _writer.Write(serial);
        }
        else
        {
            var day = value.Ticks / TimeSpan.TicksPerDay - SerialZeroDay;
            serial = day;
            length = _writer.Write(day);
        }

        EndDate(target, serial, length, hasTime ? SheetColumn.DateTimeSample : SheetColumn.DateOnlySample);
    }

    public void WriteTime(int row, int column, TimeSpan value)
    {
        var target = BeginCell(row, column);
        WriteStart(target, target.Time.Number);
        EndDate(target, value.TotalDays, _writer.Write(value.TotalDays), SheetColumn.GetElapsedTimeSample(value.TotalDays));
    }

    public void WriteTimeOfDay(int row, int column, TimeSpan value)
    {
        var target = BeginCell(row, column);
        WriteStart(target, target.GetTimeOfDay(_sheetStyle, _styles).Number);
        EndDate(target, value.TotalDays, _writer.Write(value.TotalDays), SheetColumn.TimeOfDaySample);
    }

    /// <summary>
    /// Writes the empty cells at the end of a row that have a background color, also when the row has no values.
    /// </summary>
    public void CompleteRow(int row)
    {
        if (_lastFilledColumn > 0 && (row != _row || _lastColumn < _lastFilledColumn))
            _writer.Write(BeginCell(row, _lastFilledColumn).Data.Empty);
    }

    /// <summary>
    /// Writes the totals for an export where columns can be removed or hidden, so where the label goes is not known
    /// before.
    /// </summary>
    public void WriteTotals(int row, int[] columns, string label)
    {
        if (!Array.Exists(_columns, static column => column?.Total != null))
            return;

        // The last row may have used another style, which does not know whether the column is hidden.
        var first = Array.Find(columns, column => column > 0 && _columns[column]?.GetVariant(0).IsHidden == false);
        WriteTotals(row, label.Length > 0 && first > 0 && _columns[first]!.Total == null ? first : 0, label);
    }

    /// <summary>
    /// Writes the totals of all rows between the header and this row. Without such rows, it writes nothing.
    /// </summary>
    public void WriteTotals(int row, int labelColumn, string label)
    {
        if (row <= 2)
            return;

        _totalsRow = row;
        var lastColumn = Array.FindLastIndex(_columns, static column => column?.Total != null);
        for (var index = 1; index <= Math.Max(lastColumn, labelColumn); index++)
        {
            if (_columns[index] == null)
                continue;

            // The last row may have used another style.
            var column = _columns[index] = _columns[index]!.GetVariant(0);
            BeginCell(row, index);
            if (column.Total is { Result: { } result } total)
                WriteTotal(column, total, result, index);
            else if (index == labelColumn)
                WriteText(column, column.GetTotal(_sheetStyle, _styles, usesFormat: false), label, isBold: true);
            else
                _writer.Write(CellStart.Get(column.Style).Empty);
        }
    }

    private void WriteTotal(SheetColumn column, ColumnTotal total, double result, int index)
    {
        var usesFormat = total.Kind != ExcelTotal.Count;
        var name = SheetColumn.GetName(index);
        _writer.Write(column.GetTotal(_sheetStyle, _styles, usesFormat).Formula);
        _writer.Write("SUBTOTAL(");
        _writer.Write(total.Function);
        _writer.Write(",");
        _writer.Write(name);
        _writer.Write("2:");
        _writer.Write(name);
        _writer.Write(_totalsRow - 1);
        _writer.Write(")</f><v>");
        var length = _writer.Write(result);
        if (ShouldMeasure(column))
            column.MeasureTotal(result, _writer, length, usesFormat);
        _writer.Write(ValueEnd);
    }

    /// <summary>
    /// Finishes the worksheet. No cells can be written afterwards.
    /// </summary>
    public void Complete()
    {
        if (!_hasStarted)
            Start();

        _isCompleted = true;
        if (_row > 0)
            _writer.Write("</row>");
        for (var index = 0; index < _columns.Length; index++)
            _columns[index] = _columns[index]?.CombineVariants();

        if (HasOnlyMeasured)
        {
            _writer.SetTarget(_stream);
            return;
        }

        if (_buffer != null)
        {
            _writer.SetTarget(_stream);
            WriteSheetStart();
            _writer.Flush();
            _buffer.WriteTo(_stream);
        }

        _writer.Write("</sheetData>");
        WriteAutoFilter();
        _writer.Write("</worksheet>");
    }

    private void Start()
    {
        _hasStarted = true;
        _sheetStyleIndex = _styles.GetIndex(_sheetStyle);
        foreach (var column in _columns)
            column?.ResolveStyles(_sheetStyle, _headerFill, _headerTextColor, _styles);

        if (_autoSize && _measured == null)
        {
            _isMeasuring = true;
            HasOnlyMeasured = _canReadTwice;
            _buffer = _canReadTwice ? null : new ChunkedBuffer();
            _writer.SetTarget(_buffer ?? Stream.Null);
            return;
        }

        if (_measured != null)
        {
            CopyMeasuredWidths(_measured);
        }
        else
        {
            foreach (var column in _columns)
                column?.ReserveDateWidth(DefaultWidth * CharacterPixels - PaddingPixels);
        }

        WriteSheetStart();
    }

    private void CopyMeasuredWidths(SheetWriter measured)
    {
        for (var index = 1; index < measured._columns.Length; index++)
        {
            if (measured._columns[index] is { WidestPixels: > 0 } column)
                GetColumn(index).WidestPixels = column.WidestPixels;
        }
    }

    private void WriteSheetStart()
    {
        _writer.Write($"<worksheet xmlns=\"{WorkbookPackage.MainNamespace}\">");
        if (_freezeHeader)
        {
            _writer.Write("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" ");
            _writer.Write("state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/></sheetView></sheetViews>");
        }

        _writer.Write("<sheetFormatPr defaultRowHeight=\"15\"/>");
        WriteColumns();
        _writer.Write("<sheetData>");
    }

    private void WriteAutoFilter()
    {
        if (_lastFilterColumn == 0 || _row == 0)
            return;

        _writer.Write("<autoFilter ref=\"");
        _writer.Write(SheetColumn.GetName(_firstFilterColumn));
        _writer.Write("1:");
        _writer.Write(SheetColumn.GetName(_lastFilterColumn));
        // The totals stay in place when someone filters or sorts the rows.
        _writer.Write(_totalsRow > 0 ? _totalsRow - 1 : _row);
        _writer.Write("\"/>");
    }

    private void WriteColumns()
    {
        var lastColumn = Array.FindLastIndex(_columns, static column => column != null);
        var coversWholeSheet = _sheetStyleIndex != 0;
        if (lastColumn < 0 && !coversWholeSheet)
            return;

        _writer.Write("<cols>");
        for (var index = 1; index <= lastColumn; index++)
        {
            var column = _columns[index];
            WriteColumn(
                index,
                index,
                column == null ? null : GetStoredWidth(column),
                column?.Style ?? _sheetStyleIndex,
                column is { IsHidden: true });
        }

        // The sheet-wide font and wrapping also apply to columns that are not generated.
        if (coversWholeSheet && lastColumn < MaximumColumns)
            WriteColumn(Math.Max(lastColumn, 0) + 1, MaximumColumns, width: null, _sheetStyleIndex, isHidden: false);
        _writer.Write("</cols>");
    }

    private void WriteColumn(int first, int last, double? width, int style, bool isHidden)
    {
        _writer.Write("<col min=\"");
        _writer.Write(first);
        _writer.Write("\" max=\"");
        _writer.Write(last);
        _writer.Write("\" width=\"");
        _writer.Write(width ?? DefaultWidth);
        _writer.Write("\" style=\"");
        _writer.Write(style);
        _writer.Write("\"");
        if (isHidden)
            _writer.Write(" hidden=\"1\"");
        _writer.Write(width == null ? "/>" : " customWidth=\"1\"/>");
    }

    private static double? GetStoredWidth(SheetColumn column)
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

    private SheetColumn BeginCell(int row, int column)
    {
        if (row != _row || _isCompleted)
            BeginRow(row);
        if (column != _lastColumn + 1)
            return BeginCellAfterGap(row, column);

        var target = GetColumn(column);
        _lastColumn = column;
        return target;
    }

    // Cells have no reference, because they follow the previous one. This makes files smaller and faster to write.
    // Gaps get empty cells, because some readers ignore references when other cells do not have them.
    private SheetColumn BeginCellAfterGap(int row, int column)
    {
        if (column <= _lastColumn)
            throw new InvalidOperationException("Cells must be written from left to right.");

        var target = GetColumn(column);
        if (column - _lastColumn <= MaximumFilledGap || _lastFilledColumn > 0)
        {
            for (var skipped = _lastColumn + 1; skipped < column; skipped++)
                _writer.Write((_columns[skipped]?.Data ?? CellStart.Get(_sheetStyleIndex)).Empty);
        }
        else
        {
            // An empty cell with a reference moves the position; the actual cell follows it.
            _writer.Write("<c r=\"");
            _writer.Write(SheetColumn.GetName(column - 1));
            _writer.Write(row);
            _writer.Write("\" s=\"");
            _writer.Write(_columns[column - 1]?.Style ?? _sheetStyleIndex);
            _writer.Write("\"/>");
        }

        _lastColumn = column;
        return target;
    }

    private void BeginRow(int row)
    {
        if (_isCompleted)
            throw new InvalidOperationException($"Sheet '{_name}' has been saved and can no longer be changed.");
        if (row < _row || row < 1)
            throw new InvalidOperationException("Rows must be written from top to bottom.");
        if (row > MaximumRows)
            throw new InvalidOperationException($"Sheet '{_name}' has more rows than the 1,048,576 Excel supports.");

        if (!_hasStarted)
            Start();

        _writer.Write(_row > 0 ? NextRowStart : FirstRowStart);
        _writer.Write(row);
        _writer.Write(RowStartEnd);
        _row = row;
        _lastColumn = 0;
    }

    private SheetColumn BeginNumber(int row, int column)
    {
        var target = BeginCell(row, column);
        WriteStart(target, target.Data.Number);
        return target;
    }

    private void EndNumber(SheetColumn target, double value, int length)
    {
        target.Total?.Add(value);
        if (ShouldMeasure(target))
            target.MeasureNumber(value, _writer, length);
        _writer.Write(ValueEnd);
    }

    private void EndDate(SheetColumn target, double serial, int length, string defaultSample)
    {
        target.Total?.AddDate(serial, defaultSample);
        if (ShouldMeasure(target))
            target.MeasureDate(serial, _writer, length, defaultSample);
        _writer.Write(ValueEnd);
    }

    // Also makes room for the text of checkboxes, because older versions of Excel show that instead.
    private void WriteBoolean(SheetColumn target, CellStart start, bool value)
    {
        target.Total?.Add();
        WriteStart(target, value ? start.True : start.False, BooleanValueLength);
        if (ShouldMeasure(target))
            target.MeasureText(LongestBoolean, isBold: false);
    }

    /// <summary>Writes the start of a data cell. A formula goes before the value, which is at the end of the start.</summary>
    private void WriteStart(SheetColumn target, byte[] start, int valueLength = ValueStartLength)
    {
        if (target.Formula == null)
        {
            _writer.Write(start);
            return;
        }

        _writer.Write(start, 0, start.Length - valueLength);
        target.Formula.Write(_writer, _row);
        _writer.Write(start, start.Length - valueLength, valueLength);
    }

    // The notation that keeps spaces at the start and end cannot be combined with a formula.
    private void WriteFormulaText(SheetColumn target, string text)
    {
        EnsureTextFits(text);
        WriteStart(target, target.Data.Text);
        XmlText.Write(_writer, text);
        _writer.Write(ValueEnd);
        if (ShouldMeasure(target))
            target.MeasureText(text, isBold: false);
    }

    private static void EnsureTextFits(string text)
    {
        if (text.Length > MaximumTextLength)
            throw new ArgumentException("Excel cells can hold at most 32,767 characters.", nameof(text));
    }

    private void WriteText(SheetColumn target, CellStart start, string text, bool isBold)
    {
        EnsureTextFits(text);
        if (text.Length > 0 && (text[0] <= ' ' || text[text.Length - 1] <= ' '))
        {
            _writer.Write(start.SpacedText);
            XmlText.Write(_writer, text);
            _writer.Write(SpacedTextEnd);
        }
        else
        {
            _writer.Write(start.Text);
            XmlText.Write(_writer, text);
            _writer.Write(ValueEnd);
        }

        if (ShouldMeasure(target))
            target.MeasureText(text, isBold);
    }

    private bool ShouldMeasure(SheetColumn column) => _isMeasuring && column.Width == null;

    private SheetColumn GetColumn(int index)
    {
        if ((uint)index < (uint)_columns.Length && _columns[index] is { } existing)
            return existing;

        if (index is < 1 or > MaximumColumns)
            throw new ArgumentOutOfRangeException(nameof(index), index, "Excel supports columns 1 to 16,384.");

        if (index >= _columns.Length)
            Array.Resize(ref _columns, Math.Max(index + 1, _columns.Length * 2));

        var column = new SheetColumn();
        _columns[index] = column;
        if (_hasStarted)
            column.ResolveStyles(_sheetStyle, _headerFill, _headerTextColor, _styles);
        return column;
    }

    private void EnsureNotStarted()
    {
        if (_hasStarted)
            throw new InvalidOperationException("Worksheet and column settings must be made before writing cells.");
    }
}
