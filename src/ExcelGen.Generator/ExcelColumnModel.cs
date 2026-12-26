namespace ExcelGen.Generator;

/// <summary>
/// Everything needed to generate one column. Options are null when they are not configured.
/// </summary>
internal sealed record ExcelColumnModel(
    int ExcelIndex,
    string PropertyName,
    string ColumnName,
    bool IsSupportedType,
    ExcelEnumModel? Enum,
    string? Format,
    string? Width,
    bool? IsHidden,
    int? HorizontalAlignment,
    int? VerticalAlignment,
    int? WrapText,
    bool IsNullable,
    ExcelDateType DateType);
