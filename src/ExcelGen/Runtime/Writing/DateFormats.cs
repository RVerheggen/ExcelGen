namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The formats of a column whose dates can have a time. Kept apart from the column, so that others do not pay for it.
/// </summary>
internal sealed class DateFormats(string? date, string? dateTime)
{
    private NumberFormatMeasurer? _dateMeasurer;
    private NumberFormatMeasurer? _dateTimeMeasurer;

    public string? Date { get; } = date;
    public string? DateTime { get; } = dateTime;

    /// <summary>Returns the same formats for a style with another font.</summary>
    public DateFormats Copy() => new(Date, DateTime);

    public string? Get(string? dateSample) => dateSample switch
    {
        SheetColumn.DateOnlySample => Date,
        SheetColumn.DateTimeSample => DateTime,
        _ => null
    };

    public NumberFormatMeasurer? GetMeasurer(string dateSample, FontMetrics font)
    {
        if (Get(dateSample) is not { } format)
            return null;

        return dateSample is SheetColumn.DateOnlySample
            ? _dateMeasurer ??= new NumberFormatMeasurer(format, font)
            : _dateTimeMeasurer ??= new NumberFormatMeasurer(format, font);
    }
}
