namespace ExcelGen.Generator;

internal sealed record ExcelColumnInfo(
    ExcelColumnSource Source,
    int? ExplicitOrder,
    int DeclarationIndex,
    int ExcelIndex
);
