using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// How a column shows its bool values. The texts are null when they are not configured.
/// </summary>
internal sealed record ExcelBooleanModel(ExcelBooleanStyle Style, string? TrueText, string? FalseText)
{
    public static ExcelBooleanModel? Create(IPropertySymbol property) =>
        ExcelTypeMetadata.IsBoolean(property.Type)
            ? new ExcelBooleanModel(
                (ExcelBooleanStyle)(ExcelTypeMetadata.GetColumnEnumArgument(property, "BooleanStyle") ?? 0),
                ExcelTypeMetadata.GetColumnArgument(property, "TrueText"),
                ExcelTypeMetadata.GetColumnArgument(property, "FalseText"))
            : null;
}
