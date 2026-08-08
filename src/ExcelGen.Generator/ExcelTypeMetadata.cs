using System;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelTypeMetadata
{
    public static string GetHintName(INamedTypeSymbol type) => type.Name;

    public static IPropertySymbol[] GetAnnotatedProperties(INamedTypeSymbol type) =>
        type.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(static property => property.GetAttributes().Any(IsExcelColumnAttribute))
            .ToArray();

    public static IPropertySymbol[] GetMappableProperties(INamedTypeSymbol type) =>
        GetAnnotatedProperties(type).Where(IsMappableProperty).ToArray();

    public static bool IsMappableProperty(IPropertySymbol property) =>
        !property.IsStatic &&
        property.Parameters.Length == 0 &&
        property.DeclaredAccessibility == Accessibility.Public &&
        property.GetMethod?.DeclaredAccessibility == Accessibility.Public;

    public static bool IsExcelClassAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.ExcelClassAttribute);

    public static bool IsExcelColumnAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.ExcelColumnAttribute);

    public static bool IsSupportedType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named &&
            named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = named.TypeArguments[0];
        }

        return type.SpecialType is
                   SpecialType.System_String or
                   SpecialType.System_Boolean or
                   SpecialType.System_Byte or
                   SpecialType.System_Int16 or
                   SpecialType.System_Int32 or
                   SpecialType.System_Int64 or
                   SpecialType.System_Single or
                   SpecialType.System_Double or
                   SpecialType.System_Decimal or
                   SpecialType.System_DateTime ||
               type.TypeKind == TypeKind.Enum;
    }

    public static bool TryGetNullableUnderlyingType(ITypeSymbol type, out ITypeSymbol? underlyingType)
    {
        if (type is INamedTypeSymbol named &&
            named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            underlyingType = named.TypeArguments[0];
            return true;
        }

        underlyingType = null;
        return false;
    }

    public static bool IsSupportedFormatType(ITypeSymbol type) =>
        type.SpecialType is
            SpecialType.System_Byte or
            SpecialType.System_Int16 or
            SpecialType.System_Int32 or
            SpecialType.System_Int64 or
            SpecialType.System_Single or
            SpecialType.System_Double or
            SpecialType.System_Decimal or
            SpecialType.System_DateTime;

    public static string? GetClassArgument(INamedTypeSymbol type, string name)
    {
        var attribute = type.GetAttributes().FirstOrDefault(IsExcelClassAttribute);
        return GetNamedArgument(attribute, name);
    }

    public static (byte R, byte G, byte B)? GetHeaderColor(INamedTypeSymbol type)
    {
        var color = GetClassArgument(type, "HeaderBackgroundColor");
        if (color is not { Length: 7 } || color[0] != '#')
            return null;

        return byte.TryParse(color.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red) &&
               byte.TryParse(color.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green) &&
               byte.TryParse(color.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue)
            ? (red, green, blue)
            : null;
    }

    public static int? GetColumnOrder(IPropertySymbol property)
    {
        var value = GetColumnArgument(property, "Order");
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var order) ? order : null;
    }

    public static string GetColumnName(IPropertySymbol property) =>
        GetColumnArgument(property, "ColumnName") ?? property.Name;

    public static string? GetColumnFormat(IPropertySymbol property) => GetColumnArgument(property, "Format");

    public static string? GetColumnWidth(IPropertySymbol property)
    {
        var value = GetColumnArgument(property, "Width");
        return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var width)
            ? width.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    public static bool AllowsOrderGaps(INamedTypeSymbol type) =>
        bool.TryParse(GetClassArgument(type, "AllowOrderGaps"), out var allowsGaps) && allowsGaps;

    public static int? GetClassEnumArgument(INamedTypeSymbol type, string name) =>
        ParseEnumValue(GetClassArgument(type, name));

    public static int? GetColumnEnumArgument(IPropertySymbol property, string name) =>
        ParseEnumValue(GetColumnArgument(property, name));

    public static string? GetColumnArgument(IPropertySymbol property, string name)
    {
        var attribute = property.GetAttributes().FirstOrDefault(IsExcelColumnAttribute);
        return GetNamedArgument(attribute, name);
    }

    private static string? GetNamedArgument(AttributeData? attribute, string name)
    {
        if (attribute == null)
            return null;

        var argument = attribute.NamedArguments.FirstOrDefault(pair =>
            string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase));

        if (argument.Value.Kind == TypedConstantKind.Array || argument.Value.IsNull)
            return null;

        return argument.Value.Value switch
        {
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            { } value => value.ToString(),
            _ => null
        };
    }

    private static int? ParseEnumValue(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var enumValue)
            ? enumValue
            : null;

    private static bool IsAttribute(AttributeData attribute, string metadataName) =>
        string.Equals(attribute.AttributeClass?.ToDisplayString(), metadataName, StringComparison.OrdinalIgnoreCase);
}
