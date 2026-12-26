using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// Everything needed to generate the mapper of one type, without references to Roslyn symbols. Symbols differ
/// for every compilation, so keeping them would regenerate all code on every edit.
/// </summary>
internal sealed record ExcelModel(
    ExcelTypeName Type,
    string? FontName,
    double? FontSize,
    int? WrapText,
    (byte R, byte G, byte B)? HeaderColor,
    bool AutoSizeColumns,
    bool FreezeHeader,
    bool AutoFilter,
    EquatableArray<ExcelColumnModel> Columns)
{
    public static ExcelModel Create(INamedTypeSymbol type) =>
        new(
            ExcelTypeName.Create(type),
            ExcelTypeMetadata.GetClassArgument(type, "FontName"),
            double.TryParse(
                ExcelTypeMetadata.GetClassArgument(type, "FontSize"),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var fontSize)
                ? fontSize
                : null,
            ExcelTypeMetadata.GetClassEnumArgument(type, "WrapText"),
            ExcelTypeMetadata.GetHeaderColor(type),
            IsEnabled(type, "AutoSizeColumns"),
            IsEnabled(type, "FreezeHeader"),
            IsEnabled(type, "AutoFilter"),
            new EquatableArray<ExcelColumnModel>(ExcelColumnOrdering.GetColumns(type).Select(CreateColumn)));

    private static bool IsEnabled(INamedTypeSymbol type, string setting) =>
        bool.TryParse(ExcelTypeMetadata.GetClassArgument(type, setting), out var isEnabled) && isEnabled;

    private static ExcelColumnModel CreateColumn(ExcelColumnInfo column) =>
        new(
            column.ExcelIndex,
            column.Property.Name,
            ExcelTypeMetadata.GetColumnName(column.Property),
            ExcelTypeMetadata.IsSupportedType(column.Property.Type),
            ExcelEnumModel.Create(column.Property.Type),
            ExcelTypeMetadata.GetColumnFormat(column.Property),
            ExcelTypeMetadata.GetColumnWidth(column.Property),
            bool.TryParse(ExcelTypeMetadata.GetColumnArgument(column.Property, "IsHidden"), out var isHidden) ? isHidden : null,
            ExcelTypeMetadata.GetColumnEnumArgument(column.Property, "HorizontalAlignment"),
            ExcelTypeMetadata.GetColumnEnumArgument(column.Property, "VerticalAlignment"),
            ExcelTypeMetadata.GetColumnEnumArgument(column.Property, "WrapText"),
            ExcelTypeMetadata.TryGetNullableUnderlyingType(column.Property.Type, out _),
            ExcelTypeMetadata.IsUri(column.Property.Type)
                ? !bool.TryParse(ExcelTypeMetadata.GetColumnArgument(column.Property, "IsLink"), out var isLink) || isLink
                : null,
            ExcelBooleanModel.Create(column.Property),
            ExcelTypeMetadata.GetDateType(column.Property.Type));
}
