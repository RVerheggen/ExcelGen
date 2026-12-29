namespace ExcelGen.Generator;

/// <summary>
/// A formula as the texts around the cells it uses. Cells are given as the index of their column.
/// </summary>
internal sealed record ExcelFormulaModel(EquatableArray<string> Texts, EquatableArray<int> Columns);
