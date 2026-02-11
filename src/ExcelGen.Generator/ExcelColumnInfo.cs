using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

internal sealed record ExcelColumnInfo(
    IPropertySymbol Property,
    int? ExplicitOrder,
    int DeclarationIndex,
    int ExcelIndex
);
