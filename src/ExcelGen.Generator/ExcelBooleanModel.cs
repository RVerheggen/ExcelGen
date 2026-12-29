namespace ExcelGen.Generator;

/// <summary>
/// How a column shows its bool values. The texts are null when they are not configured.
/// </summary>
internal sealed record ExcelBooleanModel(ExcelBooleanStyle Style, string? TrueText, string? FalseText)
{
    public static ExcelBooleanModel? Create(ExcelColumnSource column) =>
        ExcelTypeMetadata.IsBoolean(column.Type)
            ? new ExcelBooleanModel(
                (ExcelBooleanStyle)(ExcelTypeMetadata.GetColumnEnumArgument(column, "BooleanStyle") ?? 0),
                ExcelTypeMetadata.GetColumnArgument(column, "TrueText"),
                ExcelTypeMetadata.GetColumnArgument(column, "FalseText"))
            : null;
}
