using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// A style for cells of which the item has a certain bool property set. Settings are null when they are not configured.
/// </summary>
internal sealed record ExcelConditionalStyle(
    string Condition,
    (byte R, byte G, byte B)? TextColor,
    (byte R, byte G, byte B)? BackgroundColor,
    bool IsBold)
{
    public static EquatableArray<ExcelConditionalStyle> CreateAll(ISymbol target) =>
        new(GetAttributes(target).Select(static attribute => new ExcelConditionalStyle(
            GetCondition(attribute) ?? string.Empty,
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetNamedArgument(attribute, "TextColor")),
            ExcelTypeMetadata.ParseColor(ExcelTypeMetadata.GetNamedArgument(attribute, "BackgroundColor")),
            IsBoldSet(attribute))));

    /// <summary>
    /// Lists the attributes of a class or property. An override without its own uses those of the property it overrides.
    /// </summary>
    public static IReadOnlyList<AttributeData> GetAttributes(ISymbol target)
    {
        for (var current = target; current != null; current = (current as IPropertySymbol)?.OverriddenProperty)
        {
            var attributes = current.GetAttributes();
            var styles = attributes.Where(ExcelTypeMetadata.IsExcelStyleWhenAttribute).ToArray();
            if (styles.Length > 0 || attributes.Any(ExcelTypeMetadata.IsExcelColumnAttribute))
                return styles;
        }

        return [];
    }

    public static string? GetCondition(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as string : null;

    /// <summary>Returns why the style cannot be used, or null when it can.</summary>
    public static string? GetProblem(INamedTypeSymbol type, ISymbol target, AttributeData attribute)
    {
        if (target is IPropertySymbol targetProperty && !ExcelTypeMetadata.IsColumn(targetProperty))
            return "the property has no [ExcelColumn]";

        var condition = GetCondition(attribute);
        var property = ExcelTypeMetadata.GetVisibleProperties(type)
            .Find(candidate => string.Equals(candidate.Name, condition, StringComparison.Ordinal));
        if (property == null)
            return $"'{type.Name}' has no property with that name";
        if (property.Type.SpecialType != SpecialType.System_Boolean || !ExcelTypeMetadata.IsMappableProperty(property))
            return "the condition must be a public bool property with a getter";

        return ExcelTypeMetadata.GetNamedArgument(attribute, "TextColor") == null &&
               ExcelTypeMetadata.GetNamedArgument(attribute, "BackgroundColor") == null &&
               !IsBoldSet(attribute)
            ? "it sets no TextColor, BackgroundColor or Bold"
            : null;
    }

    private static bool IsBoldSet(AttributeData attribute) =>
        bool.TryParse(ExcelTypeMetadata.GetNamedArgument(attribute, "Bold"), out var isBold) && isBold;
}
