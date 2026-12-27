using System;
using System.Globalization;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Calculates the total of a column while its cells are written. The formula in the file gives the same result,
/// but not all programs calculate formulas.
/// </summary>
internal sealed class ColumnTotal(ExcelTotal kind)
{
    private int _count;
    private double _value;

    public ExcelTotal Kind { get; } = kind;

    /// <summary>The longest text for the dates or times in the column, or null when it has none.</summary>
    public string? DateSample { get; private set; }

    /// <summary>The function numbers of SUBTOTAL that leave out rows that are filtered or hidden.</summary>
    public int Function => Kind switch
    {
        ExcelTotal.Sum => 109,
        ExcelTotal.Average => 101,
        ExcelTotal.Count => 103,
        ExcelTotal.Min => 105,
        ExcelTotal.Max => 104,
        _ => throw new InvalidOperationException("The kind of total was not validated.")
    };

    /// <summary>The total, or null when there is none, such as the average of a column without values.</summary>
    public double? Result
    {
        get
        {
            if (_count == 0 && Kind is not (ExcelTotal.Sum or ExcelTotal.Count))
                return null;

            var result = Kind switch
            {
                ExcelTotal.Count => _count,
                ExcelTotal.Average => _value / _count,
                _ => _value
            };
            if (double.IsInfinity(result))
                return null;

            // Excel also keeps 15 digits, which turns 0.30000000000000004 into 0.3.
            return double.Parse(result.ToString("G15", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Counts a cell without a number.</summary>
    public void Add() => _count++;

    public void Add(double value)
    {
        _value = Kind switch
        {
            ExcelTotal.Min when _count > 0 => Math.Min(_value, value),
            ExcelTotal.Max when _count > 0 => Math.Max(_value, value),
            ExcelTotal.Min or ExcelTotal.Max => value,
            _ => _value + value
        };
        _count++;
    }

    public void AddDate(double serial, string sample)
    {
        Add(serial);
        if (Kind != ExcelTotal.Count && sample.Length > (DateSample?.Length ?? 0))
            DateSample = sample;
    }
}
