namespace ExcelGen.Generator;

/// <summary>The date and time types that Excel shows as a date or time.</summary>
internal enum ExcelDateType
{
    None,
    DateTime,
    DateTimeOffset,
    DateOnly,
    TimeOnly,
    TimeSpan
}
