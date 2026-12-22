using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal sealed record ExcelTypeName(string Name, string FullName)
{
    public static ExcelTypeName Create(INamedTypeSymbol type) => new(type.Name, type.ToDisplayString());
}
