using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// The names of a type. <see cref="FullName"/> starts with <c>global::</c>, so generated code never confuses it with
/// another name. <see cref="Depth"/> is the number of base types.
/// </summary>
internal sealed record ExcelTypeName(string Name, string FullName, int Depth)
{
    public string DisplayName => FullName.Replace("global::", string.Empty);

    public static ExcelTypeName Create(INamedTypeSymbol type)
    {
        var depth = 0;
        for (var current = type.BaseType; current != null; current = current.BaseType)
            depth++;

        return new ExcelTypeName(type.Name, type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), depth);
    }
}
