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
        var source = column.Source;
        var dateType = ExcelTypeMetadata.GetDateType(source.Type);
        var hasOwnFormat = ExcelTypeMetadata.HasColumnArgument(source, "Format");
        // Only these types can have a time in some rows and not in others.
        var hasDateFormats = !hasOwnFormat && (dateType is ExcelDateType.DateTime or ExcelDateType.DateTimeOffset);
        return new ExcelColumnModel(
            column.ExcelIndex,
            source.Name,
            ExcelTypeMetadata.GetColumnName(source),
            ExcelTypeMetadata.IsSupportedType(source.Type),
            ExcelTypeMetadata.IsUnsignedLong(source.Type),
            ExcelEnumModel.Create(source.Type),
            hasOwnFormat ? ExcelTypeMetadata.GetColumnFormat(source) : GetDefaultFormat(type, source.Type, dateType),
            hasDateFormats ? GetFormatSetting(type, "DateFormat") : null,
            hasDateFormats ? GetFormatSetting(type, "DateTimeFormat") : null,
            ExcelTypeMetadata.GetColumnWidth(source),
            bool.TryParse(ExcelTypeMetadata.GetColumnArgument(source, "IsHidden"), out var isHidden) ? isHidden : null,
            ExcelTypeMetadata.GetColumnEnumArgument(source, "HorizontalAlignment"),
            ExcelTypeMetadata.GetColumnEnumArgument(source, "VerticalAlignment"),
            ExcelTypeMetadata.GetBooleanArgument(ExcelTypeMetadata.GetColumnArgument(source, "WrapText")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetColumnArgument(source, "TextColor")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetColumnArgument(source, "BackgroundColor")),
            ExcelConditionalStyle.CreateAll(source.Property),
            ExcelTypeMetadata.TryGetNullableUnderlyingType(source.Type, out _),
            ExcelTypeMetadata.IsUri(source.Type)
                ? !bool.TryParse(ExcelTypeMetadata.GetColumnArgument(source, "IsLink"), out var isLink) || isLink
                : null,
            ExcelBooleanModel.Create(source),
            dateType,
            ExcelTypeMetadata.GetColumnTotal(source),
            ExcelFormula.CreateModel(source, columns),
            ExcelPathModel.Create(source));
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
