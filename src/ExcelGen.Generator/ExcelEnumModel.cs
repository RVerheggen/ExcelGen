using System;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// The names of an enum, so generated code does not need reflection to write them.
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

        // .NET decides which name to use when several members share a value, so those are left to ToString().
        var members = type.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(static field => field.HasConstantValue)
            .Select(static field => new ExcelEnumMember(
                field.Name,
                Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture)!))
            .GroupBy(static member => member.Value, StringComparer.Ordinal)
            .Where(static group => !group.Skip(1).Any())
            .Select(static group => group.First());

        return new ExcelEnumModel(
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            valueType.ToDisplayString(),
            new EquatableArray<ExcelEnumMember>(members));
    }
}
