using System;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// The texts of an enum, so generated code does not need reflection to write them.
/// </summary>
internal sealed record ExcelEnumModel(
    string FullName,
    string UnderlyingType,
    EquatableArray<ExcelEnumMember> Members)
{
    public static ExcelEnumModel? Create(ITypeSymbol type)
    {
        if (ExcelTypeMetadata.TryGetNullableUnderlyingType(type, out var underlyingType))
            type = underlyingType!;
        if (type is not INamedTypeSymbol { EnumUnderlyingType: { } valueType })
            return null;

        // .NET decides which name to use when several members share a value, so those are left to ToString(),
        // unless one of them has its own text.
        var members = type.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(static field => field.HasConstantValue)
            .GroupBy(
                static field => Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture)!,
                StringComparer.Ordinal)
            .Select(static group => (
                Value: group.Key,
                Text: group.Select(GetDisplayText).FirstOrDefault(static text => text != null) ??
                    (group.Skip(1).Any() ? null : GeneratorHelpers.Literal(group.First().Name))))
            .Where(static member => member.Text != null)
            .Select(static member => new ExcelEnumMember(member.Value, member.Text!));

        return new ExcelEnumModel(
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            valueType.ToDisplayString(),
            new EquatableArray<ExcelEnumMember>(members));
    }

    private static string? GetDisplayText(IFieldSymbol field)
    {
        var arguments = field.GetAttributes().FirstOrDefault(ExcelTypeMetadata.IsDisplayAttribute)?.NamedArguments;
        if (arguments?.FirstOrDefault(static argument => argument is { Key: "Name" }).Value.Value is not string { Length: > 0 } name)
            return null;

        // With a resource type, the name is the property that returns the text in the current language.
        return arguments.Value.FirstOrDefault(static argument => argument is { Key: "ResourceType" }).Value.Value switch
        {
            null => GeneratorHelpers.Literal(name),
            INamedTypeSymbol resources when HasPublicText(resources, name) =>
                $"{resources.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.{GeneratorHelpers.EscapeKeyword(name)} " +
                $"?? {GeneratorHelpers.Literal(field.Name)}",
            _ => null
        };
    }

    // Like .NET, which only reads public resources.
    private static bool HasPublicText(INamedTypeSymbol resources, string name)
    {
        for (var type = resources; type != null; type = type.ContainingType)
        {
            if (type.DeclaredAccessibility != Accessibility.Public)
                return false;
        }

        return resources.GetMembers(name).OfType<IPropertySymbol>().Any(static property =>
            property is { IsStatic: true, Type.SpecialType: SpecialType.System_String, GetMethod.DeclaredAccessibility: Accessibility.Public });
    }
}
