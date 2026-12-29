namespace ExcelGen.Generator;

/// <summary>
/// Everything needed to generate one column. Options are null when they are not configured. IsLink and
/// Boolean are null for columns that do not hold an address or bool. PropertyName also names columns with a path.
/// </summary>
internal sealed record ExcelColumnModel(
    int ExcelIndex,
    string PropertyName,
    string ColumnName,
    bool IsSupportedType,
    bool IsUnsignedLong,
    ExcelEnumModel? Enum,
    string? Format,
    string? DateFormat,
    string? DateTimeFormat,
    string? Width,
    bool? IsHidden,
    int? HorizontalAlignment,
    int? VerticalAlignment,
    bool? WrapText,
    (byte R, byte G, byte B)? TextColor,
    (byte R, byte G, byte B)? BackgroundColor,
    EquatableArray<ExcelConditionalStyle> Styles,
    bool IsNullable,
    bool? IsLink,
    ExcelBooleanModel? Boolean,
    ExcelDateType DateType,
    ExcelTotal Total,
    ExcelFormulaModel? Formula,
    ExcelPathModel? Path);
