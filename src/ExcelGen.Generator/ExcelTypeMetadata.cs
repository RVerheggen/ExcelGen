using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal static class ExcelTypeMetadata
{
    public static IPropertySymbol[] GetAnnotatedProperties(INamedTypeSymbol type) =>
        GetVisibleProperties(type)
            .Where(IsColumn)
            .ToArray();

    public static IPropertySymbol[] GetMappableProperties(INamedTypeSymbol type) =>
        GetAnnotatedProperties(type).Where(IsMappableProperty).ToArray();

    public static bool IsColumn(IPropertySymbol property) => GetColumnAttributes(property).Count > 0;

    public static bool IsMappableProperty(IPropertySymbol property) =>
        !property.IsStatic &&
        property.Parameters.Length == 0 &&
        property.DeclaredAccessibility == Accessibility.Public &&
        GetGetter(property)?.DeclaredAccessibility == Accessibility.Public;

    public static bool IsExcelClassAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.ExcelClassAttribute);

    public static bool IsExcelColumnAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.ExcelColumnAttribute);

    public static bool IsExcelStyleWhenAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.ExcelStyleWhenAttribute);

    public static bool IsDisplayAttribute(AttributeData attribute) =>
        IsAttribute(attribute, GeneratorNames.DisplayAttribute);

    public static bool IsSupportedType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named &&
            named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = named.TypeArguments[0];
        }

        return type.SpecialType is
                   SpecialType.System_String or
                   SpecialType.System_Char or
                   SpecialType.System_Boolean ||
               IsSupportedFormatType(type) ||
               type.TypeKind == TypeKind.Enum ||
               type is
               {
                   Name: "Guid",
                   IsValueType: true,
                   ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
               } ||
               IsUri(type);
    }

    public static bool IsNumber(ITypeSymbol type) =>
        GetDateType(type) == ExcelDateType.None &&
        IsSupportedFormatType(TryGetNullableUnderlyingType(type, out var underlyingType) ? underlyingType! : type);

    /// <summary>Whether the type is a number that can have decimals.</summary>
    public static bool IsDecimalNumber(ITypeSymbol type) =>
        (TryGetNullableUnderlyingType(type, out var underlyingType) ? underlyingType! : type).SpecialType is
        SpecialType.System_Decimal or SpecialType.System_Double or SpecialType.System_Single;

    public static bool IsBoolean(ITypeSymbol type) =>
        (TryGetNullableUnderlyingType(type, out var underlyingType) ? underlyingType! : type).SpecialType ==
        SpecialType.System_Boolean;

    public static bool IsUri(ITypeSymbol type) =>
        type is
        {
            Name: "Uri",
            IsReferenceType: true,
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
        };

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
            SpecialType.System_SByte or
            SpecialType.System_Int16 or
            SpecialType.System_UInt16 or
            SpecialType.System_Int32 or
            SpecialType.System_UInt32 or
            SpecialType.System_Int64 or
            SpecialType.System_UInt64 or
            SpecialType.System_Single or
            SpecialType.System_Double or
            SpecialType.System_Decimal ||
        GetDateType(type) != ExcelDateType.None;

    /// <summary>Recognizes types by name, because older frameworks do not have all of them.</summary>
    public static ExcelDateType GetDateType(ITypeSymbol type)
    {
        if (TryGetNullableUnderlyingType(type, out var underlyingType))
            type = underlyingType!;
        if (type is not
            {
                IsValueType: true,
                ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
            })
        {
            return ExcelDateType.None;
        }

        return type.Name switch
        {
            "DateTime" => ExcelDateType.DateTime,
            "DateTimeOffset" => ExcelDateType.DateTimeOffset,
            "DateOnly" => ExcelDateType.DateOnly,
            "TimeOnly" => ExcelDateType.TimeOnly,
            "TimeSpan" => ExcelDateType.TimeSpan,
            _ => ExcelDateType.None
        };
    }

    /// <summary>
    /// Gets a setting of the class, or the default of the project when the class does not mention it. A class can
    /// set <c>null</c> to go back to the built-in default.
    /// </summary>
    public static string? GetClassArgument(INamedTypeSymbol type, string name)
    {
        var attribute = type.GetAttributes().FirstOrDefault(IsExcelClassAttribute);
        return attribute != null && attribute.NamedArguments.Any(pair => string.Equals(pair.Key, name, StringComparison.Ordinal))
            ? GetNamedArgument(attribute, name)
            : GetNamedArgument(GetDefaultsAttribute(type.ContainingAssembly), name);
    }

    /// <summary>Gets a setting that is written on the class itself.</summary>
    public static string? GetOwnClassArgument(INamedTypeSymbol type, string name) =>
        GetNamedArgument(type.GetAttributes().FirstOrDefault(IsExcelClassAttribute), name);

    public static AttributeData? GetDefaultsAttribute(IAssemblySymbol assembly) =>
        assembly.GetAttributes().FirstOrDefault(static attribute => IsAttribute(attribute, GeneratorNames.ExcelDefaultsAttribute));

    public static (byte R, byte G, byte B)? ParseColor(string? color)
    {
        if (color is not { Length: 7 } || color[0] != '#')
            return null;

        return byte.TryParse(color.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red) &&
               byte.TryParse(color.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green) &&
               byte.TryParse(color.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue)
            ? (red, green, blue)
            : null;
    }

    public static int? GetColumnOrder(ExcelColumnSource column)
    {
        var value = GetColumnArgument(column, "Order");
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var order) ? order : null;
    }

    public static string GetColumnName(ExcelColumnSource column) =>
        GetColumnArgument(column, "Name") ?? column.Name;

    public static string? GetColumnFormat(ExcelColumnSource column) => GetColumnArgument(column, "Format");

    public static string? GetColumnWidth(ExcelColumnSource column)
    {
        var value = GetColumnArgument(column, "Width");
        return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var width)
            ? width.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    public static bool AllowsOrderGaps(INamedTypeSymbol type) =>
        bool.TryParse(GetClassArgument(type, "AllowOrderGaps"), out var allowsGaps) && allowsGaps;

    public static bool? GetBooleanArgument(string? value) => bool.TryParse(value, out var isEnabled) ? isEnabled : null;

    public static bool IsUnsignedLong(ITypeSymbol type) =>
        (TryGetNullableUnderlyingType(type, out var underlyingType) ? underlyingType! : type).SpecialType ==
        SpecialType.System_UInt64;

    public static int? GetClassEnumArgument(INamedTypeSymbol type, string name) =>
        ParseEnumValue(GetClassArgument(type, name));

    public static int? GetColumnEnumArgument(ExcelColumnSource column, string name) =>
        ParseEnumValue(GetColumnArgument(column, name));

    public static ExcelTotal GetColumnTotal(ExcelColumnSource column) =>
        (ExcelTotal)(GetColumnEnumArgument(column, "Total") ?? 0);

    /// <summary>Whether the attribute sets this argument, also when it sets it to null.</summary>
    public static bool HasColumnArgument(ExcelColumnSource column, string name) =>
        column.Attribute.NamedArguments.Any(pair => string.Equals(pair.Key, name, StringComparison.Ordinal));

    public static string? GetColumnArgument(ExcelColumnSource column, string name)
    {
        return GetNamedArgument(column.Attribute, name);
    }

    /// <summary>
    /// Lists declared and inherited properties, base types first. An override keeps the position of the
    /// property it overrides, and a member declared with <c>new</c> removes the property it hides.
    /// </summary>
    public static List<IPropertySymbol> GetVisibleProperties(INamedTypeSymbol type)
    {
        var hierarchy = new Stack<INamedTypeSymbol>();
        for (var current = type; current != null; current = current.BaseType)
            hierarchy.Push(current);

        var properties = new List<IPropertySymbol>();
        foreach (var current in hierarchy)
        {
            var declared = new List<IPropertySymbol>();
            foreach (var member in current.GetMembers())
            {
                var property = member as IPropertySymbol;
                if (property is { IsOverride: true, IsIndexer: false })
                {
                    var index = properties.FindIndex(candidate => HasSameName(candidate, property));
                    if (index >= 0)
                    {
                        properties[index] = property;
                        continue;
                    }
                }
                else if (property is not { IsIndexer: true } && IsAccessibleToGeneratedCode(member, type))
                {
                    properties.RemoveAll(candidate => HasSameName(candidate, member));
                }

                if (property != null)
                    declared.Add(property);
            }

            properties.AddRange(declared);
        }

        return properties;
    }

    private static bool HasSameName(ISymbol left, ISymbol right) =>
        string.Equals(left.Name, right.Name, StringComparison.Ordinal);

    private static bool IsAccessibleToGeneratedCode(ISymbol member, INamedTypeSymbol type) =>
        member.DeclaredAccessibility == Accessibility.Public ||
        member.DeclaredAccessibility is Accessibility.Internal or Accessibility.ProtectedOrInternal &&
        SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, type.ContainingAssembly);

    /// <summary>
    /// Returns the attributes that make columns of a property. An override without its own uses those of the property it
    /// overrides.
    /// </summary>
    public static IReadOnlyList<AttributeData> GetColumnAttributes(IPropertySymbol property)
    {
        for (var current = property; current != null; current = current.OverriddenProperty)
        {
            var attributes = current.GetAttributes().Where(IsExcelColumnAttribute).ToArray();
            if (attributes.Length > 0)
                return attributes;
        }

        return [];
    }

    // An override may declare only a setter and inherit its getter.
    private static IMethodSymbol? GetGetter(IPropertySymbol property)
    {
        for (var current = property; current != null; current = current.OverriddenProperty)
        {
            if (current.GetMethod is { } getter)
                return getter;
        }

        return null;
    }

    public static string? GetNamedArgument(AttributeData? attribute, string name)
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

    // Comparing the short name first avoids building the full name of every other attribute.
    private static bool IsAttribute(AttributeData attribute, string metadataName) =>
        attribute.AttributeClass is { } type &&
        metadataName.EndsWith(type.Name, StringComparison.Ordinal) &&
        string.Equals(type.ToDisplayString(), metadataName, StringComparison.Ordinal);
}
