using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// The formula of a column, split at the names in braces.
/// </summary>
internal sealed class ExcelFormula(IReadOnlyList<string> texts, IReadOnlyList<string> names)
{
    /// <summary>The texts around the names, so one more than there are names.</summary>
    public IReadOnlyList<string> Texts { get; } = texts;

    public IReadOnlyList<string> Names { get; } = names;

    /// <summary>Returns the formula as it is written, or null when the column has none.</summary>
    public static string? GetText(IPropertySymbol property) => ExcelTypeMetadata.GetColumnArgument(property, "Formula");

    /// <summary>Returns null for a column without a formula. Expects a formula without problems.</summary>
    public static ExcelFormulaModel? CreateModel(IPropertySymbol property, IReadOnlyList<ExcelColumnInfo> columns)
    {
        if (GetText(property) is not { } text || !ExcelFormulaParser.TryParse(text, out var formula, out _))
            return null;

        return new ExcelFormulaModel(
            new EquatableArray<string>(formula.Texts),
            new EquatableArray<int>(formula.Names.Select(name => IndexOf(columns, name))));
    }

    /// <summary>
    /// Returns the names of all columns that the formula uses, including those in ranges such as {First}:{Last}.
    /// </summary>
    public IEnumerable<string> GetUsedColumns(IReadOnlyList<ExcelColumnInfo> columns)
    {
        for (var index = 0; index < Names.Count; index++)
        {
            yield return Names[index];
            if (index == 0 || Texts[index].Trim() is not ":")
                continue;

            var first = IndexOf(columns, Names[index - 1]);
            var last = IndexOf(columns, Names[index]);
            for (var between = Math.Min(first, last) + 1; between < Math.Max(first, last); between++)
                yield return columns[between].Property.Name;
        }
    }

    private static int IndexOf(IReadOnlyList<ExcelColumnInfo> columns, string name)
    {
        for (var index = 0; index < columns.Count; index++)
        {
            if (string.Equals(columns[index].Property.Name, name, StringComparison.Ordinal))
                return index;
        }

        return -1;
    }
}
