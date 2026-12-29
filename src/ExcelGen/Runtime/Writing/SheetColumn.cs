using System;
using System.Collections.Generic;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Settings of one column, plus the cell starts it uses once writing has started.
/// </summary>
internal sealed class SheetColumn
{
    private const int ShortDateFormat = 14;
    private const int ShortDateTimeFormat = 22;
    private const int TimeOfDayFormat = 21;
    private const int ElapsedTimeFormat = 46;

    // Dates without a format are shown in the reader's regional format, so assume the longest common one.
    public const string DateOnlySample = "00-00-0000";
    public const string DateTimeSample = "00-00-0000 00:00";
    public const string TimeOfDaySample = "00:00:00";
    public const string ElapsedTimeSample = "000:00:00";
    public const string LongElapsedTimeSample = "000000:00:00";

    // The column itself followed by its other styles, or null when it has only one. All of them share this list.
    private List<SheetColumn>? _variants;
    private int _variantIndex;
    private CellStart? _timeOfDay;
    private CellStart? _link;
    private CellStart? _checkbox;
    private NumberFormatMeasurer? _measurer;
    private FontMetrics? _dataFont;
    private FontMetrics? _headerFont;

    public string? Format { get; set; }

    /// <summary>The formats of dates when the column has no <see cref="Format"/>, or null for the regional ones.</summary>
    public DateFormats? DateFormats { get; set; }

    public ExcelHorizontalAlignment Horizontal { get; set; } = ExcelHorizontalAlignment.General;
    public ExcelVerticalAlignment Vertical { get; set; } = ExcelVerticalAlignment.Bottom;
    public bool? Wrap { get; set; }
    public string? TextColor { get; set; }
    public string? Fill { get; set; }
    public bool IsBold { get; private set; }
    public double? Width { get; set; }
    public bool IsHidden { get; set; }

    /// <summary>Set when the column holds dates or times: the text to make room for when they have no format.</summary>
    public string? DateSample { get; set; }

    /// <summary>Set when the totals row shows a result for this column. Shared by all styles of the column.</summary>
    public ColumnTotal? Total { get; set; }

    /// <summary>Set when the cells have a formula next to their value. Shared by all styles of the column.</summary>
    public ColumnFormula? Formula { get; set; }

    public FontStyle Font { get; private set; }

    /// <summary>The style of the whole column. Without its colors, because those stop at the last row.</summary>
    public int Style { get; private set; }

    public CellStart Header { get; private set; } = CellStart.Get(0);
    public CellStart Data { get; private set; } = CellStart.Get(0);
    public CellStart Date { get; private set; } = CellStart.Get(0);
    public CellStart DateTime { get; private set; } = CellStart.Get(0);
    public CellStart Time { get; private set; } = CellStart.Get(0);

    /// <summary>The width in pixels that fits the measured cells, or zero when nothing was measured.</summary>
    public double WidestPixels { get; set; }

    public void AddVariant(string? textColor, string? fill, bool isBold)
    {
        _variants ??= [this];
        _variants.Add(new SheetColumn
        {
            _variants = _variants,
            _variantIndex = _variants.Count,
            TextColor = textColor,
            Fill = fill,
            IsBold = isBold
        });
    }

    public SheetColumn GetVariant(int index)
    {
        if (index == _variantIndex)
            return this;

        return _variants != null && (uint)index < (uint)_variants.Count
            ? _variants[index]
            : throw new ArgumentOutOfRangeException(nameof(index), index, "The column has no style with this number.");
    }

    /// <summary>Returns the column itself, with room for the cells in all of its styles.</summary>
    public SheetColumn CombineVariants()
    {
        if (_variants == null)
            return this;

        var column = _variants[0];
        foreach (var variant in _variants)
            column.AddWidth(variant.WidestPixels);
        return column;
    }

    public void ResolveStyles(CellStyle sheetStyle, string? headerFill, string? headerTextColor, StyleTable styles)
    {
        var style = GetStyle(sheetStyle);
        Font = style.Font;
        Style = styles.GetIndex(style with { Font = style.Font with { Color = null, Bold = false }, Fill = null });
        // The number format is meant for data; one with a text section could alter or hide the header.
        Header = CellStart.Get(styles.GetIndex(style with
        {
            Font = style.Font with { Bold = true, Color = headerTextColor },
            Fill = headerFill,
            Format = null
        }));
        Data = CellStart.Get(styles.GetIndex(style));
        Date = GetDefaultFormat(style, ShortDateFormat, styles, DateFormats?.Date);
        DateTime = GetDefaultFormat(style, ShortDateTimeFormat, styles, DateFormats?.DateTime);
        Time = GetDefaultFormat(style, ElapsedTimeFormat, styles);

        for (var index = 1; _variantIndex == 0 && index < _variants?.Count; index++)
        {
            var variant = _variants[index];
            variant.CopyUnsetSettings(this);
            variant.ResolveStyles(sheetStyle, headerFill, headerTextColor, styles);
        }
    }

    private void CopyUnsetSettings(SheetColumn column)
    {
        Format = column.Format;
        DateFormats = column.DateFormats?.Copy();
        Horizontal = column.Horizontal;
        Vertical = column.Vertical;
        Wrap = column.Wrap;
        Width = column.Width;
        Total = column.Total;
        Formula = column.Formula;
        TextColor ??= column.TextColor;
        Fill ??= column.Fill;
    }

    // Few columns need this one, so other columns do not pay for it.
    public CellStart GetTimeOfDay(CellStyle sheetStyle, StyleTable styles) =>
        _timeOfDay ??= GetDefaultFormat(GetStyle(sheetStyle), TimeOfDayFormat, styles);

    public CellStart GetLink(CellStyle sheetStyle, StyleTable styles)
    {
        if (_link != null)
            return _link;

        var style = GetStyle(sheetStyle);
        return _link = CellStart.Get(styles.GetIndex(style with { Font = style.Font with { IsLink = true } }));
    }

    public CellStart GetCheckbox(CellStyle sheetStyle, StyleTable styles) =>
        _checkbox ??= CellStart.Get(styles.GetIndex(GetStyle(sheetStyle) with { IsCheckbox = true }));

    /// <summary>Returns the style of a total, or of other cells in the totals row, which do not use the number format.</summary>
    public CellStart GetTotal(CellStyle sheetStyle, StyleTable styles, bool usesFormat)
    {
        var style = GetStyle(sheetStyle);
        return CellStart.Get(styles.GetIndex(style with
        {
            Font = style.Font with { Bold = true, Color = null },
            Fill = null,
            Format = usesFormat ? GetFormat(Total?.DateSample) : null,
            BuiltInFormat = usesFormat && Format == null ? GetBuiltInFormat(Total?.DateSample) : 0
        }));
    }

    public static string GetElapsedTimeSample(double days) =>
        Math.Abs(days) * 24 < 1000 ? ElapsedTimeSample : LongElapsedTimeSample;

    public void MeasureText(string text, bool isBold) =>
        AddWidth((isBold ? HeaderFont : DataFont).Measure(text));

    public void MeasureTotal(double value, Utf8Writer writer, int length, bool usesFormat)
    {
        var format = usesFormat ? GetFormat(Total?.DateSample) : null;
        if (format == null && Total?.DateSample is { } sample)
            MeasureText(sample.Length == ElapsedTimeSample.Length ? GetElapsedTimeSample(value) : sample, isBold: true);
        else
            AddWidth(new NumberFormatMeasurer(format, HeaderFont).Measure(value, writer, length));
    }

    /// <summary>Makes room for the last characters that were written, which must be ASCII.</summary>
    public void MeasureLast(Utf8Writer writer, int length) =>
        AddWidth(writer.MeasureLast(length, length, DataFont));

    // Centered text needs the same space on its other side to stay clear of the button.
    public void MeasureHeaderWithButton(string text, double buttonPixels) =>
        AddWidth(HeaderFont.Measure(text) + (Horizontal == ExcelHorizontalAlignment.Center ? 2 : 1) * buttonPixels);

    // The text of the number is the last thing the writer wrote.
    public void MeasureNumber(double value, Utf8Writer writer, int length) =>
        AddWidth(Measurer.Measure(value, writer, length));

    public void MeasureDate(double value, Utf8Writer writer, int length, string defaultSample) =>
        AddWidth(GetDateMeasurer(defaultSample)?.Measure(value, writer, length) ?? DataFont.Measure(defaultSample));

    /// <summary>Makes room for dates without looking at them, unless the normal width is enough.</summary>
    public void ReserveDateWidth(double normalPixels)
    {
        if (DateSample == null || Width != null)
            return;

        var isTotal = Total is { Kind: not ExcelTotal.Count };
        var font = isTotal || _variants?.Exists(static variant => variant.IsBold) == true ? HeaderFont : DataFont;
        var sample = isTotal && DateSample is ElapsedTimeSample ? LongElapsedTimeSample : DateSample;
        var pixels = MeasureSample(sample, font);
        if (DateSample is DateTimeSample) // Also has dates without a time, which can have a longer format.
            pixels = Math.Max(pixels, MeasureSample(DateOnlySample, font));
        if (pixels > normalPixels)
            AddWidth(pixels);
    }

    private double MeasureSample(string sample, FontMetrics font) =>
        GetFormat(sample) is { } format ? new NumberFormatMeasurer(format, font).DateWidth : font.Measure(sample);

    private string? GetFormat(string? dateSample) => Format ?? DateFormats?.Get(dateSample);

    private NumberFormatMeasurer? GetDateMeasurer(string dateSample) =>
        Format == null ? DateFormats?.GetMeasurer(dateSample, DataFont) : Measurer;

    private FontMetrics DataFont => _dataFont ??= new FontMetrics(Font);
    private FontMetrics HeaderFont => _headerFont ??= new FontMetrics(Font with { Bold = true });
    private NumberFormatMeasurer Measurer => _measurer ??= new NumberFormatMeasurer(Format, DataFont);

    private CellStyle GetStyle(CellStyle sheetStyle) => sheetStyle with
    {
        Font = sheetStyle.Font with { Color = TextColor, Bold = IsBold },
        Fill = Fill,
        Format = Format,
        Horizontal = Horizontal,
        Vertical = Vertical,
        Wrap = Wrap ?? sheetStyle.Wrap
    };

    private void AddWidth(double pixels) => WidestPixels = Math.Max(WidestPixels, pixels);

    private CellStart GetDefaultFormat(CellStyle style, int builtInFormat, StyleTable styles, string? format = null) =>
        Format == null ? CellStart.Get(styles.GetIndex(style with { Format = format, BuiltInFormat = builtInFormat })) : Data;

    private static int GetBuiltInFormat(string? dateSample) => dateSample switch
    {
        null => 0,
        DateOnlySample => ShortDateFormat,
        DateTimeSample => ShortDateTimeFormat,
        TimeOfDaySample => TimeOfDayFormat,
        _ => ElapsedTimeFormat
    };

    public static string GetName(int index)
    {
        var name = string.Empty;
        for (; index > 0; index = (index - 1) / 26)
            name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }
}
