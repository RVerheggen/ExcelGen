using System;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Settings of one column, plus the style indexes its cells use once writing has started.
/// </summary>
internal sealed class SheetColumn
{
    private const int ShortDateFormat = 14;
    private const int ShortDateTimeFormat = 22;
    private const int ElapsedTimeFormat = 46;

    private NumberFormatMeasurer? _measurer;
    private FontMetrics? _dataFont;
    private FontMetrics? _headerFont;
    private double _widestPixels;

    public SheetColumn(int index)
    {
        Name = GetName(index);
    }

    public string Name { get; }
    public string? Format { get; set; }
    public ExcelHorizontalAlignment Horizontal { get; set; } = ExcelHorizontalAlignment.General;
    public ExcelVerticalAlignment Vertical { get; set; } = ExcelVerticalAlignment.Bottom;
    public bool? Wrap { get; set; }
    public double? Width { get; set; }
    public bool IsHidden { get; set; }

    public FontStyle Font { get; private set; }
    public int Style { get; private set; }
    public int HeaderStyle { get; private set; }
    public int DateStyle { get; private set; }
    public int DateTimeStyle { get; private set; }
    public int TimeStyle { get; private set; }

    /// <summary>The width in pixels that fits the measured cells, or zero when nothing was measured.</summary>
    public double WidestPixels => _widestPixels;

    public void ResolveStyles(CellStyle sheetStyle, string? headerFill, StyleTable styles)
    {
        var style = sheetStyle with
        {
            Format = Format,
            Horizontal = Horizontal,
            Vertical = Vertical,
            Wrap = Wrap ?? sheetStyle.Wrap
        };

        Font = style.Font;
        Style = styles.GetIndex(style);
        // The number format is meant for data; one with a text section could alter or hide the header.
        HeaderStyle = styles.GetIndex(style with { Font = style.Font with { Bold = true }, Fill = headerFill, Format = null });
        DateStyle = GetDefaultFormatStyle(style, ShortDateFormat, styles);
        DateTimeStyle = GetDefaultFormatStyle(style, ShortDateTimeFormat, styles);
        TimeStyle = GetDefaultFormatStyle(style, ElapsedTimeFormat, styles);
    }

    public void MeasureText(string text, bool isHeader) =>
        AddWidth((isHeader ? HeaderFont : DataFont).Measure(text));

    public void MeasureNumber(double value, string text) =>
        AddWidth(Measurer.Measure(value, text));

    // Dates without a format are shown in the reader's regional format, so assume the longest common one.
    public void MeasureDate(double value, string text, string defaultSample) =>
        AddWidth(Format == null ? DataFont.Measure(defaultSample) : Measurer.Measure(value, text));

    private FontMetrics DataFont => _dataFont ??= new FontMetrics(Font);
    private FontMetrics HeaderFont => _headerFont ??= new FontMetrics(Font with { Bold = true });
    private NumberFormatMeasurer Measurer => _measurer ??= new NumberFormatMeasurer(Format, DataFont);

    private void AddWidth(double pixels) => _widestPixels = Math.Max(_widestPixels, pixels);

    private int GetDefaultFormatStyle(CellStyle style, int builtInFormat, StyleTable styles) =>
        Format == null ? styles.GetIndex(style with { BuiltInFormat = builtInFormat }) : Style;

    private static string GetName(int index)
    {
        var name = string.Empty;
        for (; index > 0; index = (index - 1) / 26)
            name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }
}
