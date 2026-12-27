namespace ExcelGen;

/// <summary>
/// What the totals row below the data shows for a column. Filtered rows and empty cells do not count.
/// </summary>
public enum ExcelTotal
{
    /// <summary>
    /// Nothing. Without a total on any column, there is no totals row.
    /// </summary>
    None = 0,

    /// <summary>
    /// The sum of numbers or elapsed times.
    /// </summary>
    Sum = 1,

    /// <summary>
    /// The average of numbers or elapsed times.
    /// </summary>
    Average = 2,

    /// <summary>
    /// The number of cells with a value. Works for all types.
    /// </summary>
    Count = 3,

    /// <summary>
    /// The lowest number, or the earliest date or time.
    /// </summary>
    Min = 4,

    /// <summary>
    /// The highest number, or the latest date or time.
    /// </summary>
    Max = 5
}
