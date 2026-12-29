using System.Collections.Generic;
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
    public bool HasTotals => Columns.Any(static column => column.Total != ExcelTotal.None);

    public static ExcelModel Create(INamedTypeSymbol type)
    {
        var columns = ExcelColumnOrdering.GetColumns(type);
        return new ExcelModel(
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
            new EquatableArray<ExcelColumnModel>(columns.Select(column => CreateColumn(type, column, columns))));
    }

    private static bool IsEnabled(INamedTypeSymbol type, string setting) =>
        bool.TryParse(ExcelTypeMetadata.GetClassArgument(type, setting), out var isEnabled) && isEnabled;

    private static ExcelColumnModel CreateColumn(INamedTypeSymbol type, ExcelColumnInfo column, IReadOnlyList<ExcelColumnInfo> columns)
    {
        var dateType = ExcelTypeMetadata.GetDateType(column.Property.Type);
        var hasOwnFormat = ExcelTypeMetadata.HasColumnArgument(column.Property, "Format");
        // Only these types can have a time in some rows and not in others.
        var hasDateFormats = !hasOwnFormat && (dateType is ExcelDateType.DateTime or ExcelDateType.DateTimeOffset);
        return new ExcelColumnModel(
            column.ExcelIndex,
            column.Property.Name,
            ExcelTypeMetadata.GetColumnName(column.Property),
            ExcelTypeMetadata.IsSupportedType(column.Property.Type),
            ExcelTypeMetadata.IsUnsignedLong(column.Property.Type),
            ExcelEnumModel.Create(column.Property.Type),
            hasOwnFormat ? ExcelTypeMetadata.GetColumnFormat(column.Property) : GetDefaultFormat(type, column.Property.Type, dateType),
            hasDateFormats ? GetFormatSetting(type, "DateFormat") : null,
            hasDateFormats ? GetFormatSetting(type, "DateTimeFormat") : null,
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
            dateType,
            ExcelTypeMetadata.GetColumnTotal(column.Property),
            ExcelFormula.CreateModel(column.Property, columns));
    }

    private static string? GetDefaultFormat(INamedTypeSymbol type, ITypeSymbol propertyType, ExcelDateType dateType)
    {
        if (dateType == ExcelDateType.DateOnly)
            return GetFormatSetting(type, "DateFormat");

        return ExcelTypeMetadata.IsDecimalNumber(propertyType) ? GetFormatSetting(type, "DecimalFormat") : null;
    }

    private static string? GetFormatSetting(INamedTypeSymbol type, string setting) =>
        ExcelTypeMetadata.GetClassArgument(type, setting) is { } format && !string.IsNullOrWhiteSpace(format) ? format : null;
}
