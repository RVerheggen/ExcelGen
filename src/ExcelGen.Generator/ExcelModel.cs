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
    bool? WrapText,
    (byte R, byte G, byte B)? HeaderColor,
    (byte R, byte G, byte B)? HeaderTextColor,
    bool AutoSizeColumns,
    bool FreezeHeader,
    bool AutoFilter,
    string TotalLabel,
    EquatableArray<ExcelConditionalStyle> RowStyles,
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
            ExcelTypeMetadata.GetBooleanArgument(ExcelTypeMetadata.GetClassArgument(type, "WrapText")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetClassArgument(type, "HeaderBackgroundColor")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetClassArgument(type, "HeaderTextColor")),
            IsEnabled(type, "AutoSizeColumns"),
            IsEnabled(type, "FreezeHeader"),
            IsEnabled(type, "AutoFilter"),
            ExcelTypeMetadata.GetClassArgument(type, "TotalLabel") ?? "Total",
            ExcelConditionalStyle.CreateAll(type),
            new EquatableArray<ExcelColumnModel>(ExcelColumnOrdering.GetColumns(type).Select(CreateColumn)));

    private static bool IsEnabled(INamedTypeSymbol type, string setting) =>
        bool.TryParse(ExcelTypeMetadata.GetClassArgument(type, setting), out var isEnabled) && isEnabled;

    private static ExcelColumnModel CreateColumn(ExcelColumnInfo column) =>
        new(
            column.ExcelIndex,
            column.Property.Name,
            ExcelTypeMetadata.GetColumnName(column.Property),
            ExcelTypeMetadata.IsSupportedType(column.Property.Type),
            ExcelTypeMetadata.IsUnsignedLong(column.Property.Type),
            ExcelEnumModel.Create(column.Property.Type),
            ExcelTypeMetadata.GetColumnFormat(column.Property),
            ExcelTypeMetadata.GetColumnWidth(column.Property),
            bool.TryParse(ExcelTypeMetadata.GetColumnArgument(column.Property, "IsHidden"), out var isHidden) ? isHidden : null,
            ExcelTypeMetadata.GetColumnEnumArgument(column.Property, "HorizontalAlignment"),
            ExcelTypeMetadata.GetColumnEnumArgument(column.Property, "VerticalAlignment"),
            ExcelTypeMetadata.GetBooleanArgument(ExcelTypeMetadata.GetColumnArgument(column.Property, "WrapText")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetColumnArgument(column.Property, "TextColor")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetColumnArgument(column.Property, "BackgroundColor")),
            ExcelConditionalStyle.CreateAll(column.Property),
            ExcelTypeMetadata.TryGetNullableUnderlyingType(column.Property.Type, out _),
            ExcelTypeMetadata.IsUri(column.Property.Type)
                ? !bool.TryParse(ExcelTypeMetadata.GetColumnArgument(column.Property, "IsLink"), out var isLink) || isLink
                : null,
            ExcelBooleanModel.Create(column.Property),
            ExcelTypeMetadata.GetDateType(column.Property.Type),
            ExcelTypeMetadata.GetColumnTotal(column.Property));
}
