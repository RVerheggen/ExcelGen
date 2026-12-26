namespace ExcelGen.Generator;

/// <summary>
/// Everything needed to generate one column. Options are null when they are not configured, and IsLink is null
/// for columns that do not hold an address.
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
    bool? IsLink,
    ExcelDateType DateType);
